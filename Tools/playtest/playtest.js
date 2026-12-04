// Scripted playtest of The Shift's web build in headless Chromium.
// 1. Checks the real input path: clicks "Begin the climb", walks with W, jumps, looks with the mouse,
//    mines with the left button, picks a slot with a number key and places with the right button.
// 2. Hands control to the in-game autopilot, which uses the same input layer to gather blocks, fall off an
//    island on purpose, bridge gaps, climb and walk the cave to the summit.
// 2b. At the summit the boss encounter begins; the in-game boss bot fights it through to the freed whale's flight
//    and the ending.
// 3. Records frame rate, console errors and screenshots along the way, then writes playtest-report.json.
const fs = require("fs");
const path = require("path");
const { launch, summarizeFps, OUTPUT } = require("./harness");

const TIMEOUT_MINUTES = Number(process.env.PLAYTEST_MINUTES || 16);

(async () => {
  const h = await launch();
  const report = { gpu: h.gpu, checks: {}, timeline: [], screenshots: [] };
  const check = (name, ok, detail) => {
    report.checks[name] = { ok: !!ok, detail };
    console.log(`${ok ? "PASS" : "FAIL"}  ${name}${detail ? "  (" + detail + ")" : ""}`);
  };
  const log = (text) => {
    report.timeline.push(`${new Date().toISOString().slice(11, 19)} ${text}`);
    console.log("      " + text);
  };
  console.log("GPU:", h.gpu);

  try {
    let s = await h.waitFor((st) => st.state === "Title" && st.worldReady, 180000, "title screen");
    check("title screen loads with the world built", true, `${s.vertices} vertices`);
    report.screenshots.push(await h.shot("play-00-title"));
    await h.send("nopause");

    // Click the real "Begin the climb" button.
    const vp = h.page.viewportSize();
    const scale = Math.pow(vp.width / 1920, 0.4) * Math.pow(vp.height / 1080, 0.6);
    await h.page.mouse.click(vp.width / 2 - 400 * scale, vp.height / 2 + 140 * scale);
    s = await h.waitFor((st) => st.state === "Playing", 15000, "the climb to begin after clicking the button").catch(() => null);
    check("clicking 'Begin the climb' starts the game", !!s);
    if (!s) {
      await h.send("begin");
      s = await h.waitFor((st) => st.state === "Playing", 15000, "playing state");
    }
    await h.page.waitForTimeout(2500);
    await h.send("nopause");

    // Walk forward with the real keyboard.
    let before = await h.status();
    await h.page.keyboard.down("KeyW");
    await h.page.waitForTimeout(900);
    await h.page.keyboard.up("KeyW");
    await h.page.waitForTimeout(300);
    let after = await h.status();
    const walked = Math.hypot(after.x - before.x, after.z - before.z);
    check("W walks forward", walked > 1.0, `${walked.toFixed(2)} m`);

    // Jump with Space: sample height quickly.
    before = await h.status();
    await h.page.keyboard.press("Space");
    let peak = before.y;
    for (let i = 0; i < 10; i++) {
      await h.page.waitForTimeout(60);
      const st = await h.status();
      peak = Math.max(peak, st.y);
    }
    check("Space jumps", peak - before.y > 0.4, `rose ${(peak - before.y).toFixed(2)} m`);

    // Look with the mouse.
    before = await h.status();
    await h.page.mouse.move(vp.width / 2, vp.height / 2);
    await h.page.mouse.move(vp.width / 2 + 300, vp.height / 2, { steps: 12 });
    await h.page.waitForTimeout(400);
    after = await h.status();
    const turned = Math.abs(after.yaw - before.yaw);
    check("mouse movement turns the view", turned > 2, `${turned.toFixed(1)} degrees`);

    // Moving the mouse up must look up (pitch increases), not down.
    before = await h.status();
    await h.page.mouse.move(vp.width / 2 + 300, vp.height / 2 - 160, { steps: 10 });
    await h.page.waitForTimeout(400);
    after = await h.status();
    check("moving the mouse up looks up", after.pitch > before.pitch + 2, `pitch ${before.pitch.toFixed(1)} -> ${after.pitch.toFixed(1)}`);

    // Mine with the left mouse button, looking at the ground ahead.
    await h.send(`look ${after.yaw} -55`);
    await h.page.waitForTimeout(300);
    before = await h.status();
    await h.page.mouse.down({ button: "left" });
    await h.page.waitForTimeout(2600);
    await h.page.mouse.up({ button: "left" });
    await h.page.waitForTimeout(400);
    after = await h.status();
    check("holding left click mines blocks", after.mined > before.mined, `${after.mined - before.mined} mined, inventory ${after.inventory}`);
    report.screenshots.push(await h.shot("play-01-after-mining"));

    // Choose a slot with a number key, then back.
    await h.page.keyboard.press("Digit3");
    await h.page.waitForTimeout(300);
    const slot = (await h.status()).selectedSlot;
    await h.page.keyboard.press("Digit1");
    await h.page.waitForTimeout(300);
    check("number keys choose a hotbar slot", slot === 2, `slot ${slot + 1}`);

    // Place with the right mouse button.
    await h.send(`look ${after.yaw + 40} -40`);
    await h.page.waitForTimeout(300);
    before = await h.status();
    await h.page.mouse.click(vp.width / 2, vp.height / 2, { button: "right" });
    await h.page.waitForTimeout(500);
    after = await h.status();
    check("right click places a block", after.placed > before.placed, `${after.placed - before.placed} placed`);
    report.screenshots.push(await h.shot("play-02-after-placing"));
    await h.send("freelook");

    // Hand over to the autopilot for the full climb.
    await h.send("bot");
    log("autopilot started");
    const fpsSamples = [];
    const start = Date.now();
    let lastPhase = "";
    let lastIsland = "";
    let fallShot = false;
    let whaleShot = false;
    let creatureScare = false;
    let nightShot = false;
    let lastPeriodicShot = 0;
    while (Date.now() - start < TIMEOUT_MINUTES * 60000) {
      await h.page.waitForTimeout(500);
      s = await h.status();
      if (!s) continue;
      if (s.fps > 0) fpsSamples.push(s.fps);
      if (s.botPhase !== lastPhase) {
        log(`phase: ${s.botPhase}  (pos ${s.x.toFixed(0)},${s.y.toFixed(0)},${s.z.toFixed(0)}, inventory ${s.inventory}, fps ${s.fps.toFixed(0)})`);
        lastPhase = s.botPhase;
      }
      if (s.island && s.island !== lastIsland) {
        log(`reached island: ${s.island}`);
        lastIsland = s.island;
        report.screenshots.push(await h.shot(`play-island-${s.island.toLowerCase()}`));
      }
      if (s.falling && !fallShot) {
        await h.page.waitForTimeout(900);
        report.screenshots.push(await h.shot("play-falling"));
        fallShot = true;
        log("falling into the clouds");
      }
      if (!whaleShot && s.whaleDistance > 0 && s.whaleDistance < 140 && !s.falling) {
        report.screenshots.push(await h.shot("play-whale-nearby"));
        whaleShot = true;
        log(`whale passed within ${s.whaleDistance.toFixed(0)} m`);
      }
      if (s.creaturesFleeing > 0) creatureScare = true;
      if (!nightShot && s.timeOfDay > 0.7) {
        report.screenshots.push(await h.shot("play-night"));
        nightShot = true;
        log("night has fallen");
      }
      if (Date.now() - lastPeriodicShot > 60000) {
        lastPeriodicShot = Date.now();
        report.screenshots.push(await h.shot(`play-t${Math.round((Date.now() - start) / 1000)}`));
      }
      if (s.botDone || s.botFailure || s.state === "Ending" || s.state === "Boss") {
        break;
      }
    }
    s = await h.status();
    // The summit shot plays (as the Ending state) before the boss encounter takes over.
    if (s.summit && s.state === "Ending") {
      report.screenshots.push(await h.shot("summit-cutscene"));
      s = await h.waitFor((st) => st.state !== "Ending", 15000, "the summit cutscene to hand over to the boss encounter").catch(() => s);
    }
    const reachedSummit = s.summit;
    const climbStatus = s;

    // The summit starts the boss encounter: the boss bot plays it through to the freed whale's flight and the ending.
    let bossEnded = false;
    if (s.state === "Boss") {
      log("summit reached: the boss encounter begins");
      report.screenshots.push(await h.shot("boss-arrival"));
      await h.send("bossbot");
      let lastStage = "";
      const bossStart = Date.now();
      while (Date.now() - bossStart < 15 * 60000) {
        await h.page.waitForTimeout(500);
        s = await h.status();
        if (!s) continue;
        if (s.fps > 0) fpsSamples.push(s.fps);
        const stage = `${s.bossStage}${s.bossStage === "Fight" ? "/" + s.bossPhase : ""}`;
        if (stage !== lastStage) {
          log(`boss: ${stage}  (health ${s.bossHealth.toFixed(0)}, falls ${s.falls}, fps ${s.fps.toFixed(0)})`);
          lastStage = stage;
          await h.page.waitForTimeout(1500);
          report.screenshots.push(await h.shot(`boss-${stage.replace("/", "-").toLowerCase()}`));
        }
        if (s.state === "Ending") {
          bossEnded = true;
          await h.page.waitForTimeout(3000);
          report.screenshots.push(await h.shot("play-ending"));
          break;
        }
        if (s.bossBot === "failed") break;
      }
      s = await h.status();
    }
    report.finalStatus = s;
    check("falling off an island triggers the long fall and returns the player", climbStatus.botFallTest && climbStatus.falls >= 1, `falls ${climbStatus.falls}`);
    check("a tuft creature reacted to the player (fled from mining nearby)", creatureScare, creatureScare ? "saw one flee" : "none fled");
    check("the autopilot reached the summit", reachedSummit, `play time ${Math.round(climbStatus.playTime)} s, mined ${climbStatus.mined}, placed ${climbStatus.placed}`);
    check("the boss encounter played through to the ending", bossEnded && s.state === "Ending", `boss stage ${s.bossStage}, bot ${s.bossBot}`);
    check("no rescue teleports were needed", climbStatus.botTeleports === 0, `${climbStatus.botTeleports} teleports`);
    report.gameFps = summarizeFps(fpsSamples);
    report.browserFps = summarizeFps(await h.rafSamples());
    check("holds 60 fps (game counter)", report.gameFps.p5 >= 55, `avg ${report.gameFps.avg}, 5th percentile ${report.gameFps.p5}, min ${report.gameFps.min}`);
    check("holds 60 fps (browser frames)", report.browserFps.p5 >= 55, `avg ${report.browserFps.avg}, 5th percentile ${report.browserFps.p5}, min ${report.browserFps.min}`);

    if (s.state === "Ending") {
      // Click the real "Back to the title" button: the scene reloads and the world is rebuilt.
      await h.page.mouse.click(vp.width / 2 + 230 * scale, vp.height - 110 * scale);
      const back = await h.waitFor((st) => st.state === "Title" && st.worldReady && st.playTime === 0, 120000, "title after the ending").catch(() => null);
      check("'Back to the title' reloads the title with the world rebuilt", !!back);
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
