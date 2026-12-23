"use client";

import Image from "next/image";
import { useEffect, useRef, useState } from "react";
import { GUIDES, type GuideId } from "@/lib/content";
import type { Framing } from "./avatar-scene";

export const guideModel = (id: GuideId) => `/guides/${id}.glb`;

type Props = {
  guide: GuideId;
  /** Live voice loudness, 0–1. */
  level?: () => number;
  listening?: boolean;
  framing?: Framing;
  yaw?: number;
  className?: string;
  priority?: boolean;
};

const silent = () => 0;

/**
 * A living 3D guide. Shows the studio portrait instantly, then cross-fades to
 * the real-time character once WebGL and the model are ready. Remount with a
 * new `key` to change guide.
 */
export function GuideAvatar({ guide, level = silent, listening = false, framing = "bust", yaw, className = "", priority }: Props) {
  const host = useRef<HTMLDivElement>(null);
  const live = useRef({ level, listening });
  const [ready, setReady] = useState(false);

  useEffect(() => {
    live.current = { level, listening };
  }, [level, listening]);

  useEffect(() => {
    let disposed = false;
    let unmount: (() => void) | null = null;
    const el = host.current;
    if (!el) return;
    import("./avatar-scene")
      .then(({ mountAvatar }) =>
        mountAvatar(el, {
          url: guideModel(guide),
          framing,
          yaw,
          level: () => live.current.level(),
          listening: () => live.current.listening,
          onReady: () => !disposed && setReady(true),
        }),
      )
      .then((stop) => {
        if (disposed) stop();
        else unmount = stop;
      })
      .catch((error) => {
        // WebGL or the model is unavailable: the studio portrait stays.
        console.warn(`Lumen: live ${guide} unavailable, showing portrait.`, error);
      });
    return () => {
      disposed = true;
      unmount?.();
    };
  }, [guide, framing, yaw]);

  const info = GUIDES[guide];
  return (
    <div ref={host} className={`relative ${className}`} role="img" aria-label={`${info.name}, ${info.role}`}>
      <Image
        src={info.portrait}
        alt=""
        fill
        priority={priority}
        sizes="(max-width: 1024px) 80vw, 40vw"
        className={`pointer-events-none object-contain object-bottom transition-opacity duration-700 ${ready ? "opacity-0" : "opacity-100"} ${framing === "half" ? "scale-[0.82] origin-bottom" : ""}`}
      />
    </div>
  );
}
