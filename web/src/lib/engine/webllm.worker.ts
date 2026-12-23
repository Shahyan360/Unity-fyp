import { WebWorkerMLCEngineHandler } from "@mlc-ai/web-llm";

// Runs the in-browser model off the main thread so the UI stays smooth.
const handler = new WebWorkerMLCEngineHandler();
self.onmessage = (message: MessageEvent) => handler.onmessage(message);
