"use client";

import { useEffect, useRef, useState } from "react";
import type { GuideId, WorldId } from "@/lib/content";
import { WORLDS_3D } from "@/lib/worlds3d";
import type { Insets, WorldHandle, WorldMode, WorldStats } from "./world-scene";

export interface LiveWorldApi {
  capture: () => string | null;
  stats: () => WorldStats | null;
}

export type ViewRequest = { kind: "exhibit"; name: string; at: number } | { kind: "guide"; at: number } | null;

type Props = {
  world: WorldId;
  accent: string;
  guides: GuideId[];
  active: GuideId;
  exhibits: { name: string; accent?: string }[];
  mode: WorldMode;
  request: ViewRequest;
  level: () => number;
  listening: () => boolean;
  thinking: () => boolean;
  reducedMotion: () => boolean;
  insets: () => Insets;
  onHotspot: (name: string) => void;
  onGaze: (name: string | null) => void;
  onProgress: (fraction: number, label: string) => void;
  onReady: () => void;
  onError: () => void;
  apiRef: React.RefObject<LiveWorldApi | null>;
};

/**
 * The 3D world with the guides standing in it. One renderer draws the scene
 * and every character, so they share light, shadow and camera.
 */
export function LiveWorld(props: Props) {
  const host = useRef<HTMLDivElement>(null);
  const handle = useRef<WorldHandle | null>(null);
  const [ready, setReady] = useState(false);
  const live = useRef(props);
  const initial = useRef({ guides: props.guides, active: props.active, mode: props.mode, exhibits: props.exhibits, accent: props.accent });

  useEffect(() => {
    live.current = props;
  });

  useEffect(() => {
    const config = WORLDS_3D[props.world];
    const apiRef = live.current.apiRef;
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
          guides: initial.current.guides,
          active: initial.current.active,
          exhibits: initial.current.exhibits,
          level: () => live.current.level(),
          listening: () => live.current.listening(),
          thinking: () => live.current.thinking(),
          reducedMotion: () => live.current.reducedMotion(),
          insets: () => live.current.insets(),
          onHotspot: (name) => live.current.onHotspot(name),
          onGaze: (name) => live.current.onGaze(name),
          onProgress: (f, label) => live.current.onProgress(f, label),
          onReady: () => {
            setReady(true);
            live.current.onReady();
          },
        });
        if (disposed) {
          mounted.dispose();
          return;
        }
        handle.current = mounted;
        mounted.setActive(live.current.active);
        mounted.setMode(live.current.mode);
        apiRef.current = { capture: () => mounted?.capture() ?? null, stats: () => mounted?.stats() ?? null };
        // `?qa` exposes a camera hook for reproducible screenshots; only the instance React kept registers it.
        if (new URLSearchParams(window.location.search).has("qa")) {
          const m = mounted;
          (window as unknown as { __lumenWorld?: unknown }).__lumenWorld = { peek: m.peek, release: m.release, where: m.where };
        }
      } catch (error) {
        console.warn("3D world unavailable; keeping the still scene.", error);
        if (!disposed) live.current.onError();
      }
    })();
    return () => {
      disposed = true;
      const w = window as unknown as { __lumenWorld?: { peek: unknown } };
      if (mounted && w.__lumenWorld?.peek === mounted.peek) delete w.__lumenWorld;
      mounted?.dispose();
      handle.current = null;
      apiRef.current = null;
    };
  }, [props.world]);

  useEffect(() => {
    handle.current?.setMode(props.mode);
  }, [props.mode]);

  useEffect(() => {
    handle.current?.setActive(props.active);
  }, [props.active]);

  useEffect(() => {
    const r = props.request;
    if (!r || !handle.current) return;
    if (r.kind === "exhibit") handle.current.showExhibit(r.name);
    else handle.current.showGuide();
  }, [props.request]);

  return <div ref={host} className="absolute inset-0 transition-opacity duration-1000" style={{ opacity: ready ? 1 : 0 }} data-testid="live-world" />;
}
