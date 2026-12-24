"use client";

import { useEffect, useRef, useState } from "react";
import type { GuideId, WorldId } from "@/lib/content";
import { WORLDS_3D } from "@/lib/worlds3d";
import type { WorldHandle, WorldMode } from "./world-scene";

/** The explorable 3D world behind a conversation. Fades in over the still image once it renders. */
export function LiveWorld({ world, accent, guide, exhibits, mode, focus, onHotspot, onReady }: {
  world: WorldId;
  accent: string;
  guide: GuideId;
  exhibits: string[];
  mode: WorldMode;
  focus: { name: string; at: number } | null;
  onHotspot: (name: string) => void;
  onReady?: () => void;
}) {
  const host = useRef<HTMLDivElement>(null);
  const handle = useRef<WorldHandle | null>(null);
  const [ready, setReady] = useState(false);
  const hotspot = useRef(onHotspot);
  const readyCb = useRef(onReady);
  const initial = useRef({ guide, mode, exhibits, accent });

  useEffect(() => {
    hotspot.current = onHotspot;
    readyCb.current = onReady;
  });

  useEffect(() => {
    const config = WORLDS_3D[world];
    if (!config || !host.current) return;
    let disposed = false;
    let mounted: WorldHandle | null = null;
    (async () => {
      try {
        const { mountWorld } = await import("./world-scene");
        if (disposed || !host.current) return;
        mounted = await mountWorld(host.current, {
          config,
          accent: initial.current.accent,
          guideUrl: `/guides/${initial.current.guide}.glb`,
          exhibits: initial.current.exhibits,
          onHotspot: (name) => hotspot.current(name),
          onReady: () => {
            setReady(true);
            readyCb.current?.();
          },
        });
        if (disposed) mounted.dispose();
        else {
          handle.current = mounted;
          mounted.setMode(initial.current.mode);
        }
      } catch (error) {
        console.warn("3D world unavailable; keeping the still scene.", error);
      }
    })();
    return () => {
      disposed = true;
      mounted?.dispose();
      handle.current = null;
    };
  }, [world]);

  useEffect(() => {
    initial.current.mode = mode;
    handle.current?.setMode(mode);
  }, [mode]);

  useEffect(() => {
    initial.current.guide = guide;
    handle.current?.setGuide(`/guides/${guide}.glb`);
  }, [guide]);

  useEffect(() => {
    if (focus) handle.current?.focus(focus.name);
  }, [focus]);

  return <div ref={host} className="absolute inset-0 transition-opacity duration-1000" style={{ opacity: ready ? 1 : 0 }} />;
}
