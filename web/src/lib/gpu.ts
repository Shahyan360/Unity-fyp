/**
 * Whether WebGL runs on the CPU (SwiftShader, llvmpipe, Microsoft Basic Render) rather than a GPU.
 * Creating a WebGL context is slow there (seconds on a busy machine), so the answer is remembered in
 * this browser: worlds skip their detection context, and the decorative live guides keep their portrait.
 */
const KEY = "lumen.softwareGL";
const SOFTWARE = /swiftshader|llvmpipe|softpipe|software|basic render/i;

export function isSoftwareContext(gl: WebGLRenderingContext | WebGL2RenderingContext) {
  try {
    const info = gl.getExtension("WEBGL_debug_renderer_info");
    return SOFTWARE.test(String(gl.getParameter(info ? info.UNMASKED_RENDERER_WEBGL : gl.RENDERER)));
  } catch {
    return false;
  }
}

/** The last answer seen in this browser, or null if no WebGL context has been checked yet. */
export function knownSoftware(): boolean | null {
  try {
    const v = localStorage.getItem(KEY);
    return v === "1" ? true : v === "0" ? false : null;
  } catch {
    return null;
  }
}

export function rememberSoftware(software: boolean) {
  try {
    localStorage.setItem(KEY, software ? "1" : "0");
  } catch {
    /* storage unavailable: detect again next time */
  }
}
