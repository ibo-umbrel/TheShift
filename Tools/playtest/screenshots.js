// Takes screenshots of the web build from every view of every level, in headless Chromium, in one continuous
// session: each level's views, then straight to its summit, two shots of the cutscene while the next level streams
// in, then the next level's views. The view names come from the game (each level's generator describes its own views).
// Usage: node screenshots.js   (expects Builds/Web to exist)
const fs = require("fs");
const path = require("path");
const { launch, summarizeFps, OUTPUT } = require("./harness");

(async () => {
  const h = await launch();
  const report = { gpu: h.gpu, browser: h.executablePath, shots: [], levels: {}, cutscenes: [] };
  console.log("GPU:", h.gpu);
  try {
    let s = await h.waitFor((st) => st.state === "Title" && st.worldReady, 180000, "title screen with world ready");
    await h.page.waitForTimeout(3000);
    report.shots.push(await h.shot("web-l1-00-title"));
    await h.send("nopause");
    await h.send("begin");
    s = await h.waitFor((st) => st.state === "Playing" && st.level === 1, 60000, "level 1 playing");
    const lastLevel = s.lastLevel;
    await h.page.waitForTimeout(2500);
    for (let level = 1; level <= lastLevel; level++) {
      s = await h.status();
      const spots = s.spotNames.split(",").filter((n) => n);
      const rafFrom = (await h.rafSamples()).length;
      for (let i = 0; i < spots.length; i++) {
        await h.send(`spot ${i}`);
        await h.page.waitForTimeout(2500);
        report.shots.push(await h.shot(`web-l${level}-${String(i + 1).padStart(2, "0")}-${spots[i]}`));
      }
      report.levels[level] = { spots, finalStatus: await h.status(), fps: summarizeFps((await h.rafSamples()).slice(rafFrom)) };
      if (level === lastLevel) {
        break;
      }
      // On to the next level the way a player gets there: stand on the summit and let the cutscene play.
      await h.send("time 0.04");
      await h.send("summit");
      await h.waitFor((st) => st.state === "Cutscene", 20000, `level ${level} summit cutscene`);
      const cutRaf = (await h.rafSamples()).length;
      await h.page.waitForTimeout(1500);
      report.shots.push(await h.shot(`web-cutscene-l${level}-1`));
      await h.page.waitForTimeout(3000);
      report.shots.push(await h.shot(`web-cutscene-l${level}-2`));
      s = await h.waitFor((st) => st.state === "Playing" && st.level === level + 1, 120000, `level ${level + 1} playing`);
      report.cutscenes.push({ from: level, status: s, fps: summarizeFps((await h.rafSamples()).slice(cutRaf)) });
      await h.page.waitForTimeout(1500);
      report.shots.push(await h.shot(`web-l${level + 1}-00-start`));
    }
  } catch (e) {
    report.error = String(e);
    await h.shot("web-error");
  }
  report.consoleErrors = h.errors;
  fs.writeFileSync(path.join(OUTPUT, "screenshots-report.json"), JSON.stringify(report, null, 2));
  const fps = {};
  for (const [level, data] of Object.entries(report.levels)) {
    fps[level] = data.fps;
  }
  console.log(JSON.stringify({ error: report.error, shots: report.shots.length, fps, cutscenes: report.cutscenes.map((c) => ({ from: c.from, fps: c.fps, loaded: c.status.loadedLevels })), consoleErrors: report.consoleErrors.length }, null, 2));
  await h.close();
  process.exit(report.error ? 1 : 0);
})();
