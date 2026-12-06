// Shared helpers for driving The Shift's web build in headless Chromium.
const fs = require("fs");
const os = require("os");
const path = require("path");
const { chromium } = require("playwright-core");
const { createServer } = require("./serve");

const OUTPUT = path.join(__dirname, "output");

function findChromium() {
  const candidates = [];
  const base = path.join(os.homedir(), "AppData", "Local", "ms-playwright");
  if (fs.existsSync(base)) {
    for (const dir of fs.readdirSync(base).sort().reverse()) {
      if (dir.startsWith("chromium-")) {
        candidates.push(path.join(base, dir, "chrome-win64", "chrome.exe"));
      }
    }
  }
  candidates.push("C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe");
  return candidates.find((c) => fs.existsSync(c));
}

// PLAYTEST_PORT picks another port when 8765 is taken or reserved by Windows.
async function launch({ port = Number(process.env.PLAYTEST_PORT || 8765), width = 1920, height = 1080 } = {}) {
  fs.mkdirSync(OUTPUT, { recursive: true });
  const server = createServer();
  await new Promise((resolve) => server.listen(port, resolve));
  const executablePath = findChromium();
  const browser = await chromium.launch({
    executablePath,
    headless: true,
    args: [
      "--use-angle=d3d11",
      "--enable-gpu",
      "--ignore-gpu-blocklist",
      "--enable-webgl",
      "--autoplay-policy=no-user-gesture-required"
    ]
  });
  const context = await browser.newContext({ viewport: { width, height }, deviceScaleFactor: 1 });
  const page = await context.newPage();
  const consoleLines = [];
  const errors = [];
  page.on("console", (msg) => {
    const line = `${msg.type()}: ${msg.text()}`;
    consoleLines.push(line);
    if (msg.type() === "error") {
      errors.push(msg.text());
    }
  });
  page.on("pageerror", (err) => errors.push("pageerror: " + err.message));
  page.on("response", (res) => {
    if (res.status() >= 400) {
      consoleLines.push(`http ${res.status()}: ${res.url()}`);
    }
  });

  // Count real browser frames, independent of the game's own counter.
  await page.addInitScript(() => {
    window.__rafSamples = [];
    let last = performance.now();
    let frames = 0;
    let windowStart = last;
    function tick(now) {
      frames++;
      if (now - windowStart >= 1000) {
        window.__rafSamples.push(frames * 1000 / (now - windowStart));
        frames = 0;
        windowStart = now;
      }
      last = now;
      requestAnimationFrame(tick);
    }
    requestAnimationFrame(tick);
  });

  await page.goto(`http://localhost:${port}/`, { waitUntil: "load" });
  const gpu = await page.evaluate(() => {
    const c = document.createElement("canvas");
    const gl = c.getContext("webgl2");
    if (!gl) return "no webgl2";
    const ext = gl.getExtension("WEBGL_debug_renderer_info");
    return ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER);
  });

  async function status() {
    return page.evaluate(() => window.__shiftStatus || null);
  }

  async function waitFor(predicate, timeoutMs, label) {
    const start = Date.now();
    while (Date.now() - start < timeoutMs) {
      const s = await status();
      if (s && predicate(s)) {
        return s;
      }
      await page.waitForTimeout(250);
    }
    throw new Error(`Timed out waiting for ${label}`);
  }

  async function send(command) {
    await page.evaluate((cmd) => window.unityInstance && window.unityInstance.SendMessage("PlaytestBridge", "Command", cmd), command);
  }

  async function shot(name) {
    const file = path.join(OUTPUT, `${name}.png`);
    await page.screenshot({ path: file });
    return file;
  }

  async function rafSamples() {
    return page.evaluate(() => window.__rafSamples.slice());
  }

  async function close() {
    fs.writeFileSync(path.join(OUTPUT, "browser-console.log"), consoleLines.join("\n"));
    await browser.close();
    server.close();
  }

  return { page, status, waitFor, send, shot, rafSamples, close, errors, consoleLines, gpu, executablePath };
}

function summarizeFps(samples) {
  if (!samples.length) return { avg: 0, min: 0, p5: 0, count: 0 };
  const sorted = samples.slice().sort((a, b) => a - b);
  const avg = samples.reduce((a, b) => a + b, 0) / samples.length;
  return {
    avg: Math.round(avg * 10) / 10,
    min: Math.round(sorted[0] * 10) / 10,
    p5: Math.round(sorted[Math.floor(sorted.length * 0.05)] * 10) / 10,
    count: samples.length
  };
}

module.exports = { launch, summarizeFps, OUTPUT };
