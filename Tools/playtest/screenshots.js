// Takes screenshots of the web build from several spots, in headless Chromium.
// Usage: node screenshots.js   (expects Builds/Web to exist)
const fs = require("fs");
const path = require("path");
const { launch, summarizeFps, OUTPUT } = require("./harness");

const SPOTS = ["meadow", "steps-to-falls", "falls-pool", "skyglass-cave", "garden", "summit", "island-edge", "night", "whale", "tuft"];

(async () => {
  const h = await launch();
  const report = { gpu: h.gpu, browser: h.executablePath, shots: [] };
  console.log("GPU:", h.gpu);
  try {
    await h.waitFor((s) => s.state === "Title" && s.worldReady, 180000, "title screen with world ready");
    await h.page.waitForTimeout(3000);
    report.shots.push(await h.shot("web-00-title"));
    await h.send("begin");
    await h.waitFor((s) => s.state === "Playing", 20000, "playing state");
    await h.page.waitForTimeout(2500);
    for (let i = 0; i < SPOTS.length; i++) {
      await h.send(`spot ${i}`);
      await h.page.waitForTimeout(2500);
      report.shots.push(await h.shot(`web-${String(i + 1).padStart(2, "0")}-${SPOTS[i]}`));
    }
    const s = await h.status();
    report.finalStatus = s;
    report.fps = summarizeFps(await h.rafSamples());
  } catch (e) {
    report.error = String(e);
    await h.shot("web-error");
  }
  report.consoleErrors = h.errors;
  fs.writeFileSync(path.join(OUTPUT, "screenshots-report.json"), JSON.stringify(report, null, 2));
  console.log(JSON.stringify({ error: report.error, fps: report.fps, consoleErrors: report.consoleErrors.length }, null, 2));
  await h.close();
  process.exit(report.error ? 1 : 0);
})();
