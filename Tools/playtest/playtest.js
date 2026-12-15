// Scripted playtest of The Shift's web build in headless Chromium, across the continuous climb.
// 1. Checks the real input path: clicks "Begin the climb" and level 1 in the level select, walks with W, jumps,
//    looks with the mouse, mines with the left button, picks a slot with a number key and places with the right button.
// 2. Hands control to the in-game autopilot, which uses the same input layer to gather blocks, fall off on purpose
//    (on every level, to test the checkpoint), bridge gaps, climb, jump and reach each summit.
// 3. At each summit with a level after it, watches the cutscene: the next level must stream in during it, the
//    climb must carry on from where the last level finished, and the level before the previous one must unload.
//    By default a small test level is added after the last real one (the "streamtest" command), so the move from
//    the next level shows the level before it unloading once the climb has three levels; set PLAYTEST_STREAMTEST=0 to
//    climb the real levels only.
// 4. Records frame rate (also during each load), console errors and screenshots, then writes playtest-report.json.
const fs = require("fs");
const path = require("path");
const { launch, summarizeFps, OUTPUT } = require("./harness");

const TIMEOUT_MINUTES = Number(process.env.PLAYTEST_MINUTES || 50);
const STREAM_TEST = process.env.PLAYTEST_STREAMTEST !== "0";
// How far from the finish the climb may carry on, in metres.
const RESUME_TOLERANCE = 0.6;

(async () => {
  const h = await launch();
  const report = { gpu: h.gpu, checks: {}, timeline: [], screenshots: [], levels: {}, transitions: [] };
  const check = (name, ok, detail) => {
    report.checks[name] = { ok: !!ok, detail };
    console.log(`${ok ? "PASS" : "FAIL"}  ${name}${detail ? "  (" + detail + ")" : ""}`);
  };
  const log = (text) => {
    report.timeline.push(`${new Date().toISOString().slice(11, 19)} ${text}`);
    console.log("      " + text);
  };
  console.log("GPU:", h.gpu);

  const vp = h.page.viewportSize();
  const scale = Math.pow(vp.width / 1920, 0.4) * Math.pow(vp.height / 1080, 0.6);

  // Walk, jump, look, mine, pick a slot and place, with the real keyboard and mouse.
  async function inputChecks(level) {
    const name = (text) => `level ${level}: ${text}`;
    let before = await h.status();
    await h.page.keyboard.down("KeyW");
    await h.page.waitForTimeout(900);
    await h.page.keyboard.up("KeyW");
    await h.page.waitForTimeout(300);
    let after = await h.status();
    const walked = Math.hypot(after.x - before.x, after.z - before.z);
    check(name("W walks forward"), walked > 1.0, `${walked.toFixed(2)} m`);

    before = await h.status();
    await h.page.keyboard.press("Space");
    let peak = before.y;
    for (let i = 0; i < 10; i++) {
      await h.page.waitForTimeout(60);
      const st = await h.status();
      peak = Math.max(peak, st.y);
    }
    check(name("Space jumps"), peak - before.y > 0.4, `rose ${(peak - before.y).toFixed(2)} m`);

    before = await h.status();
    await h.page.mouse.move(vp.width / 2, vp.height / 2);
    await h.page.mouse.move(vp.width / 2 + 300, vp.height / 2, { steps: 12 });
    await h.page.waitForTimeout(400);
    after = await h.status();
    const turned = Math.abs(after.yaw - before.yaw);
    check(name("mouse movement turns the view"), turned > 2, `${turned.toFixed(1)} degrees`);

    before = await h.status();
    await h.page.mouse.move(vp.width / 2 + 300, vp.height / 2 - 160, { steps: 10 });
    await h.page.waitForTimeout(400);
    after = await h.status();
    check(name("moving the mouse up looks up"), after.pitch > before.pitch + 2, `pitch ${before.pitch.toFixed(1)} -> ${after.pitch.toFixed(1)}`);

    await h.send(`look ${after.yaw} -55`);
    await h.page.waitForTimeout(300);
    before = await h.status();
    await h.page.mouse.down({ button: "left" });
    await h.page.waitForTimeout(2600);
    await h.page.mouse.up({ button: "left" });
    await h.page.waitForTimeout(400);
    after = await h.status();
    check(name("holding left click mines blocks"), after.mined > before.mined, `${after.mined - before.mined} mined, inventory ${after.inventory}`);
    report.screenshots.push(await h.shot(`play-l${level}-01-after-mining`));

    await h.page.keyboard.press("Digit3");
    await h.page.waitForTimeout(300);
    const slot = (await h.status()).selectedSlot;
    await h.page.keyboard.press("Digit1");
    await h.page.waitForTimeout(300);
    check(name("number keys choose a hotbar slot"), slot === 2, `slot ${slot + 1}`);

    await h.send(`look ${after.yaw + 40} -40`);
    await h.page.waitForTimeout(300);
    before = await h.status();
    await h.page.mouse.click(vp.width / 2, vp.height / 2, { button: "right" });
    await h.page.waitForTimeout(500);
    after = await h.status();
    check(name("right click places a block"), after.placed > before.placed, `${after.placed - before.placed} placed`);
    report.screenshots.push(await h.shot(`play-l${level}-02-after-placing`));
    await h.send("freelook");
  }

  // One autopilot run for the whole climb, watched level by level and through every cutscene.
  async function climbAll(lastLevel) {
    await h.send("bot");
    log("autopilot started");
    const start = Date.now();
    let s = await h.status();
    let level = s.level;
    let levelStart = Date.now();
    let fpsSamples = [];
    let rafFrom = (await h.rafSamples()).length;
    let lastPhase = "";
    let lastIsland = "";
    let fallShot = false;
    let whaleShot = false;
    let nightShot = false;
    let creatureScare = false;
    let lastPeriodicShot = 0;
    let maxLoadedWhilePlaying = 0;
    let cutscene = null;

    const finishLevel = async (st) => {
      const browserFps = summarizeFps((await h.rafSamples()).slice(rafFrom));
      report.levels[level] = { finalStatus: st, gameFps: summarizeFps(fpsSamples), browserFps, climbSeconds: Math.round((Date.now() - levelStart) / 1000), creatureScare };
    };

    while (Date.now() - start < TIMEOUT_MINUTES * 60000) {
      await h.page.waitForTimeout(cutscene ? 250 : 500);
      s = await h.status();
      if (!s) continue;
      if (s.state === "Playing") {
        if (s.fps > 0) fpsSamples.push(s.fps);
        maxLoadedWhilePlaying = Math.max(maxLoadedWhilePlaying, s.loadedCount);
      }
      if (s.botPhase !== lastPhase) {
        log(`phase: ${s.botPhase}  (level ${s.level}, waypoint ${s.botWaypoint}/${s.botWaypoints}, pos ${s.x.toFixed(0)},${s.y.toFixed(0)},${s.z.toFixed(0)}, loaded ${s.loadedLevels}, fps ${s.fps.toFixed(0)})`);
        lastPhase = s.botPhase;
      }
      if (s.island && s.island !== lastIsland && s.state === "Playing") {
        log(`reached island: ${s.island}`);
        lastIsland = s.island;
        report.screenshots.push(await h.shot(`play-l${s.level}-island-${s.island.toLowerCase().replace(/\s+/g, "-")}`));
      }
      if (s.falling && !fallShot) {
        await h.page.waitForTimeout(900);
        report.screenshots.push(await h.shot(`play-l${s.level}-falling`));
        fallShot = true;
        log(`falling into the clouds on level ${s.level}`);
      }
      if (!whaleShot && s.whaleDistance > 0 && s.whaleDistance < 140 && !s.falling && s.state === "Playing") {
        report.screenshots.push(await h.shot(`play-l${s.level}-whale-nearby`));
        whaleShot = true;
        log(`whale passed within ${s.whaleDistance.toFixed(0)} m`);
      }
      if (s.creaturesFleeing > 0) creatureScare = true;
      if (!nightShot && s.timeOfDay > 0.7 && s.state === "Playing") {
        report.screenshots.push(await h.shot(`play-l${s.level}-night`));
        nightShot = true;
      }
      if (Date.now() - lastPeriodicShot > 60000 && s.state === "Playing") {
        lastPeriodicShot = Date.now();
        report.screenshots.push(await h.shot(`play-l${s.level}-t${Math.round((Date.now() - levelStart) / 1000)}`));
      }

      // The summit cutscene: the next level streams in.
      if (s.state === "Cutscene" && !cutscene) {
        await finishLevel(s);
        // The game switches to the next level part-way through the cutscene, so take the level that was being climbed.
        cutscene = { from: level, started: Date.now(), rafFrom: (await h.rafSamples()).length, loadingSeen: false, maxLoaded: s.loadedCount, shots: 0 };
        log(`level ${level} summit reached: cutscene, loaded ${s.loadedLevels}`);
      }
      if (cutscene && s.state === "Cutscene") {
        cutscene.loadingSeen = cutscene.loadingSeen || s.loadingLevel === cutscene.from + 1;
        cutscene.maxLoaded = Math.max(cutscene.maxLoaded, s.loadedCount);
        const t = (Date.now() - cutscene.started) / 1000;
        if ((cutscene.shots === 0 && t > 1.5) || (cutscene.shots === 1 && t > 4.5)) {
          report.screenshots.push(await h.shot(`play-cutscene-l${cutscene.from}-${cutscene.shots + 1}`));
          cutscene.shots++;
        }
      }
      if (cutscene && s.state !== "Cutscene") {
        const fps = summarizeFps((await h.rafSamples()).slice(cutscene.rafFrom));
        const t = {
          from: cutscene.from, to: s.level, status: s, cutsceneBrowserFps: fps, maxLoadedDuringCutscene: cutscene.maxLoaded,
          loadingSeenDuringCutscene: cutscene.loadingSeen
        };
        report.transitions.push(t);
        const n = (text) => `level ${cutscene.from} to ${cutscene.from + 1}: ${text}`;
        check(n("the next level becomes the current one"), s.state === "Playing" && s.level === cutscene.from + 1, `state ${s.state}, level ${s.level}`);
        // The game times the load against the cutscene itself; a load this short can fall between two status polls.
        check(n("the next level loaded during the summit cutscene"),
          s.transitionFrom === cutscene.from && s.transitionTo === cutscene.from + 1 && s.transitionLoadedDuringCutscene,
          `transition ${s.transitionFrom} to ${s.transitionTo}: load ${s.transitionLoadSeconds.toFixed(2)} s over ${s.transitionLoadFrames} frames inside a ${s.transitionCutsceneSeconds.toFixed(1)} s cutscene; also seen loading by a status poll: ${cutscene.loadingSeen}`);
        check(n("the climb carries on from where the last level finished"), s.transitionResumeOffset >= 0 && s.transitionResumeOffset < RESUME_TOLERANCE,
          `resumed ${s.transitionResumeOffset.toFixed(3)} m from the finish (${s.transitionFinishX.toFixed(1)}, ${s.transitionFinishY.toFixed(1)}, ${s.transitionFinishZ.toFixed(1)})`);
        check(n("the checkpoint is the last level's finish"), Math.hypot(s.checkpointX - s.transitionFinishX, s.checkpointY - s.transitionFinishY, s.checkpointZ - s.transitionFinishZ) < 0.01,
          `checkpoint (${s.checkpointX.toFixed(1)}, ${s.checkpointY.toFixed(1)}, ${s.checkpointZ.toFixed(1)})`);
        // Only the finished level and the next one remain, whatever came before.
        const expectedAfter = `${cutscene.from},${cutscene.from + 1}`;
        check(n(cutscene.from >= 2 ? `level ${cutscene.from - 1} unloaded after level ${cutscene.from + 1} loaded` : "both levels loaded, nothing to unload yet"),
          s.transitionLevelsAfterUnload === expectedAfter && s.loadedLevels === expectedAfter,
          `after load ${s.transitionLevelsAfterLoad}, after unload ${s.transitionLevelsAfterUnload}, now ${s.loadedLevels}`);
        check(n("holds 60 fps during the load (browser frames)"), fps.p5 >= 55,
          `avg ${fps.avg}, 5th percentile ${fps.p5}, min ${fps.min}; game: worst frame while loading ${s.transitionLoadWorstFrameMs.toFixed(1)} ms, longest load step ${s.transitionLongestStepMs.toFixed(1)} ms`);
        log(`level ${s.level} begins at ${s.x.toFixed(1)},${s.y.toFixed(1)},${s.z.toFixed(1)}, loaded ${s.loadedLevels}`);
        report.screenshots.push(await h.shot(`play-l${s.level}-00-start`));
        cutscene = null;
        level = s.level;
        levelStart = Date.now();
        fpsSamples = [];
        rafFrom = (await h.rafSamples()).length;
        lastIsland = "";
        fallShot = false;
        whaleShot = false;
        nightShot = false;
        creatureScare = false;
      }
      if (s.botFailure || s.state === "Ending") {
        break;
      }
    }
    s = await h.status();
    if (s.state === "Ending") {
      await finishLevel(s);
      await h.page.waitForTimeout(4500);
      report.screenshots.push(await h.shot(`play-l${s.level}-ending`));
    }
    check("at most two levels are loaded while climbing", maxLoadedWhilePlaying <= 2,
      `most while playing ${maxLoadedWhilePlaying}; most at any moment ${s.maxLoadedCount} (the level before the previous one is unloaded right after the next one loads, inside the cutscene)`);
    check("the autopilot climbed every level and the last summit's ending played", s.state === "Ending" && s.level === lastLevel && s.levelsClimbed === lastLevel,
      `on level ${s.level} of ${lastLevel}, ${s.levelsClimbed} climbed, play time ${Math.round(s.playTime)} s${s.botFailure ? ", failure: " + s.botFailure : ""}`);
    check("falling off returns the player to the checkpoint on every level", s.botFallTest && (s.fallTests.match(/pass/g) || []).length === lastLevel, `fall tests ${s.fallTests}, falls ${s.falls}`);
    check("no rescue teleports were needed", s.botTeleports === 0, `${s.botTeleports} teleports`);
    check("a tuft creature on level 1 reacted to the player", report.levels[1] && report.levels[1].creatureScare);
    for (const [lv, data] of Object.entries(report.levels)) {
      check(`level ${lv}: holds 60 fps while climbing (game counter)`, data.gameFps.p5 >= 55, `avg ${data.gameFps.avg}, 5th percentile ${data.gameFps.p5}, min ${data.gameFps.min}`);
      check(`level ${lv}: holds 60 fps while climbing (browser frames)`, data.browserFps.p5 >= 55, `avg ${data.browserFps.avg}, 5th percentile ${data.browserFps.p5}, min ${data.browserFps.min}`);
    }
    return s;
  }

  try {
    let s = await h.waitFor((st) => st.state === "Title" && st.worldReady, 180000, "title screen");
    check("title screen loads with level 1 built and nothing before it", s.level === 1 && s.loadedLevels === "1", `${s.vertices} vertices, loaded ${s.loadedLevels}`);
    report.screenshots.push(await h.shot("play-00-title"));
    await h.send("nopause");
    if (STREAM_TEST) {
      await h.send("streamtest");
    }
    s = await h.status();
    const lastLevel = s.lastLevel;
    log(`levels in the climb: ${lastLevel}${STREAM_TEST ? " (the last is the test level)" : ""}`);

    // Click the real "Begin the climb" button, then level 1 in the level select popup it opens
    // (LevelSelectScreen: the first slot is 190 px above the centre).
    await h.page.mouse.click(vp.width / 2 - 400 * scale, vp.height / 2 + 140 * scale);
    await h.page.waitForTimeout(800);
    await h.page.mouse.click(vp.width / 2, vp.height / 2 - 190 * scale);
    s = await h.waitFor((st) => st.state === "Playing", 15000, "the climb to begin after choosing level 1").catch(() => null);
    check("'Begin the climb' then level 1 in the level select starts level 1", !!s && s.level === 1, s ? `level ${s.level}` : "");
    if (!s) {
      await h.send("level 1");
      s = await h.waitFor((st) => st.state === "Playing", 15000, "playing state");
    }
    await h.page.waitForTimeout(2500);
    await h.send("nopause");
    await inputChecks(1);
    s = await climbAll(lastLevel);

    if (s.state === "Ending") {
      await h.page.mouse.click(vp.width / 2 + 230 * scale, vp.height - 110 * scale);
      const back = await h.waitFor((st) => st.state === "Title" && st.worldReady && st.playTime === 0, 180000, "title after the ending").catch(() => null);
      check("'Back to the title' reloads the title with the reached level and the one before it", !!back && back.loadedLevels === `${lastLevel - 1},${lastLevel}`, back ? `loaded ${back.loadedLevels}` : "");
      if (back) {
        await h.page.waitForTimeout(2500);
        report.screenshots.push(await h.shot("play-back-to-title"));
      }
    }
  } catch (e) {
    report.error = String(e && e.stack || e);
    console.log("ERROR", report.error);
    await h.shot("play-error");
  }
  const unityErrors = h.errors.filter((e) => !/favicon/.test(e));
  check("no errors in the browser console", unityErrors.length === 0, `${unityErrors.length} errors`);
  report.consoleErrors = unityErrors;
  fs.writeFileSync(path.join(OUTPUT, "playtest-report.json"), JSON.stringify(report, null, 2));
  await h.close();
  const failed = Object.entries(report.checks).filter(([, v]) => !v.ok).map(([k]) => k);
  console.log(failed.length ? `\n${failed.length} check(s) failed: ${failed.join("; ")}` : "\nAll checks passed");
  process.exit(failed.length || report.error ? 1 : 0);
})();
