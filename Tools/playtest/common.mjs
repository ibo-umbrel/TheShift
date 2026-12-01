// Shared helpers: a tiny static server for the WebGL build and a headless Chrome launcher.
import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright-core";

const here = path.dirname(fileURLToPath(import.meta.url));
export const buildDir = path.resolve(here, "../../Builds/WebGL");
export const outputDir = path.resolve(here, "output");

const types = {
  ".html": "text/html", ".js": "application/javascript", ".wasm": "application/wasm",
  ".data": "application/octet-stream", ".json": "application/json", ".png": "image/png",
  ".ico": "image/x-icon", ".css": "text/css",
};

export function serve(port = 8765) {
  const server = http.createServer((req, res) => {
    const url = decodeURIComponent(req.url.split("?")[0]);
    let file = path.join(buildDir, url === "/" ? "index.html" : url);
    if (!file.startsWith(buildDir) || !fs.existsSync(file)) {
      res.writeHead(404);
      res.end("not found");
      return;
    }
    res.writeHead(200, { "Content-Type": types[path.extname(file)] || "application/octet-stream" });
    fs.createReadStream(file).pipe(res);
  });
  return new Promise((resolve) => server.listen(port, "127.0.0.1", () => resolve(server)));
}

function findChrome() {
  const candidates = [
    "C:/Program Files/Google/Chrome/Application/chrome.exe",
    "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
  ];
  return candidates.find((p) => fs.existsSync(p));
}

// Always headless: nothing opens on screen. GPU flags keep WebGL hardware accelerated.
export async function launch(width = 1920, height = 1080) {
  const browser = await chromium.launch({
    executablePath: findChrome(),
    headless: true,
    args: [
      "--headless=new",
      "--use-angle=d3d11",
      "--enable-gpu",
      "--ignore-gpu-blocklist",
      "--enable-webgl",
      "--disable-gpu-vsync",
      "--disable-frame-rate-limit",
      "--autoplay-policy=no-user-gesture-required",
      "--mute-audio",
    ],
  });
  const page = await browser.newPage({ viewport: { width, height } });
  const log = [];
  page.on("console", (m) => log.push({ type: m.type(), text: m.text() }));
  page.on("pageerror", (e) => log.push({ type: "pageerror", text: String(e) }));
  return { browser, page, log };
}

export async function openGame(page, port = 8765) {
  await page.goto(`http://127.0.0.1:${port}/`);
  await page.waitForFunction(() => window.unityInstance && window.dawnState && window.dawnState.phase === "Title", null, { timeout: 180000, polling: 500 });
  return page.evaluate(() => window.dawnState);
}

export function send(page, method, arg = "") {
  return page.evaluate(([m, a]) => window.unityInstance.SendMessage("Game", m, a), [method, String(arg)]);
}

export function state(page) {
  return page.evaluate(() => window.dawnState);
}

export async function rendererInfo(page) {
  return page.evaluate(() => {
    const c = document.createElement("canvas");
    const gl = c.getContext("webgl2");
    if (!gl) return "no webgl2";
    const ext = gl.getExtension("WEBGL_debug_renderer_info");
    return ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER);
  });
}

// Counts real browser frames for a while, independent of the game's own counter.
export async function measureFps(page, seconds = 5) {
  return page.evaluate((s) => new Promise((resolve) => {
    const times = [];
    const end = performance.now() + s * 1000;
    function tick(t) {
      times.push(t);
      if (t < end) requestAnimationFrame(tick);
      else {
        const gaps = times.slice(1).map((v, i) => v - times[i]).sort((a, b) => a - b);
        resolve({
          fps: (times.length - 1) / ((times[times.length - 1] - times[0]) / 1000),
          p95FrameMs: gaps[Math.floor(gaps.length * 0.95)],
          worstFrameMs: gaps[gaps.length - 1],
        });
      }
    }
    requestAnimationFrame(tick);
  }), seconds);
}

export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

export function ensureOutput() {
  fs.mkdirSync(outputDir, { recursive: true });
  return outputDir;
}
