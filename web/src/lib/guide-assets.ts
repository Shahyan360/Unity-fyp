/** Bump when guide models change: /guides/* is cached for a week by returning browsers. */
const GUIDE_MODELS_VERSION = "20261224";

export const guideModel = (id: string) => `/guides/${id}.glb?v=${GUIDE_MODELS_VERSION}`;