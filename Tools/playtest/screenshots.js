// Takes screenshots of the web build from several spots in both levels, in headless Chromium.
// Usage: node screenshots.js   (expects Builds/Web to exist)
const fs = require("fs");
const path = require("path");
const { launch, summarizeFps, OUTPUT } = require("./harness");

// Must match the spot lists in PlaytestBridge.
const SPOTS = {
  1: ["meadow", "steps-to-falls", "falls-pool", "skyglass-cave", "garden", "summit", "island-edge", "night", "whale", "tuft"],
  2: ["shelf", "terraces-to-twinfalls", "falls-pool", "deepglass-cave", "highgarden", "summit", "island-edge", "night", "whale", "tuft",
    "stacks", "drift-stones", "aqueduct", "bell-ruins"]
};

(async () => {
  const h = await launch();
  const report = { gpu: h.gpu, browser: h.executablePath, shots: [], levels: {} };
  console.log("GPU:", h.gpu);
  try {
    for (const level of [1, 2]) {
      if (level > 1) {
        // A fresh page starts on level 1's title again; pick the level from there.
        await h.page.reload({ waitUntil: "load" });
      }
      await h.waitFor((s) => s.state === "Title" && s.worldReady, 180000, "title screen with world ready");
      await h.page.waitForTimeout(3000);
      if (level === 1) {
        report.shots.push(await h.shot("web-l1-00-title"));
      }
      await h.send(`level ${level}`);
      await h.waitFor((s) => s.state === "Playing" && s.worldReady && s.level === level, 180000, `level ${level} playing`);
      await h.page.waitForTimeout(2500);
      const spots = SPOTS[level];
      for (let i = 0; i < spots.length; i++) {
        await h.send(`spot ${i}`);
        await h.page.waitForTimeout(2500);
        report.shots.push(await h.shot(`web-l${level}-${String(i + 1).padStart(2, "0")}-${spots[i]}`));
      }
      report.levels[level] = { finalStatus: await h.status(), fps: summarizeFps(await h.rafSamples()), consoleErrors: h.errors.length };
    }
  } catch (e) {
    report.error = String(e);
    await h.shot("web-error");
  }
  report.consoleErrors = h.errors;
  fs.writeFileSync(path.join(OUTPUT, "screenshots-report.json"), JSON.stringify(report, null, 2));
  console.log(JSON.stringify({ error: report.error, fps: { 1: report.levels[1]?.fps, 2: report.levels[2]?.fps }, consoleErrors: report.consoleErrors.length }, null, 2));
  await h.close();
  process.exit(report.error ? 1 : 0);
})();
