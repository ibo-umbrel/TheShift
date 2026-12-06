// Scripted playtest of The Shift's web build in headless Chromium, across both levels.
// 1. Checks the real input path: clicks "Begin level 1", walks with W, jumps, looks with the mouse,
//    mines with the left button, picks a slot with a number key and places with the right button.
// 2. Hands control to the in-game autopilot, which uses the same input layer to gather blocks, fall off an
//    island on purpose, bridge gaps, climb and walk the cave to the summit.
// 3. At level 1's ending, clicks "On to level 2", repeats the input checks there and climbs level 2 the same way.
// 4. Records frame rate, console errors and screenshots along the way, then writes playtest-report.json.
const fs = require("fs");
const path = require("path");
const { launch, summarizeFps, OUTPUT } = require("./harness");

// Per level: level 2 is the longer climb.
const TIMEOUT_MINUTES = { 1: Number(process.env.PLAYTEST_MINUTES || 16), 2: Number(process.env.PLAYTEST_MINUTES_LEVEL2 || 30) };

(async () => {
  const h = await launch();
  const report = { gpu: h.gpu, checks: {}, timeline: [], screenshots: [], levels: {} };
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

    // Jump with Space: sample height quickly.
    before = await h.status();
    await h.page.keyboard.press("Space");
    let peak = before.y;
    for (let i = 0; i < 10; i++) {
      await h.page.waitForTimeout(60);
      const st = await h.status();
      peak = Math.max(peak, st.y);
    }
    check(name("Space jumps"), peak - before.y > 0.4, `rose ${(peak - before.y).toFixed(2)} m`);

    // Look with the mouse.
    before = await h.status();
    await h.page.mouse.move(vp.width / 2, vp.height / 2);
    await h.page.mouse.move(vp.width / 2 + 300, vp.height / 2, { steps: 12 });
    await h.page.waitForTimeout(400);
    after = await h.status();
    const turned = Math.abs(after.yaw - before.yaw);
    check(name("mouse movement turns the view"), turned > 2, `${turned.toFixed(1)} degrees`);

    // Moving the mouse up must look up (pitch increases), not down.
    before = await h.status();
    await h.page.mouse.move(vp.width / 2 + 300, vp.height / 2 - 160, { steps: 10 });
    await h.page.waitForTimeout(400);
    after = await h.status();
    check(name("moving the mouse up looks up"), after.pitch > before.pitch + 2, `pitch ${before.pitch.toFixed(1)} -> ${after.pitch.toFixed(1)}`);

    // Mine with the left mouse button, looking at the ground ahead.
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

    // Choose a slot with a number key, then back.
    await h.page.keyboard.press("Digit3");
    await h.page.waitForTimeout(300);
    const slot = (await h.status()).selectedSlot;
    await h.page.keyboard.press("Digit1");
    await h.page.waitForTimeout(300);
    check(name("number keys choose a hotbar slot"), slot === 2, `slot ${slot + 1}`);

    // Place with the right mouse button.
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

  // Hand over to the autopilot for the full climb and watch it.
  async function climb(level) {
    const name = (text) => `level ${level}: ${text}`;
    await h.send("bot");
    log(`level ${level}: autopilot started`);
    const fpsSamples = [];
    const rafFrom = (await h.rafSamples()).length;
    const start = Date.now();
    let s;
    let lastPhase = "";
    let lastIsland = "";
    let fallShot = false;
    let whaleShot = false;
    let creatureScare = false;
    let nightShot = false;
    let lastPeriodicShot = 0;
    while (Date.now() - start < TIMEOUT_MINUTES[level] * 60000) {
      await h.page.waitForTimeout(500);
      s = await h.status();
      if (!s) continue;
      if (s.fps > 0 && s.state === "Playing") fpsSamples.push(s.fps);
      if (s.botPhase !== lastPhase) {
        log(`phase: ${s.botPhase}  (waypoint ${s.botWaypoint}/${s.botWaypoints}, pos ${s.x.toFixed(0)},${s.y.toFixed(0)},${s.z.toFixed(0)}, inventory ${s.inventory}, fps ${s.fps.toFixed(0)})`);
        lastPhase = s.botPhase;
      }
      if (s.island && s.island !== lastIsland) {
        log(`reached island: ${s.island}`);
        lastIsland = s.island;
        report.screenshots.push(await h.shot(`play-l${level}-island-${s.island.toLowerCase().replace(/\s+/g, "-")}`));
      }
      if (s.falling && !fallShot) {
        await h.page.waitForTimeout(900);
        report.screenshots.push(await h.shot(`play-l${level}-falling`));
        fallShot = true;
        log("falling into the clouds");
      }
      if (!whaleShot && s.whaleDistance > 0 && s.whaleDistance < 140 && !s.falling) {
        report.screenshots.push(await h.shot(`play-l${level}-whale-nearby`));
        whaleShot = true;
        log(`whale passed within ${s.whaleDistance.toFixed(0)} m`);
      }
      if (s.creaturesFleeing > 0) creatureScare = true;
      if (!nightShot && s.timeOfDay > 0.7) {
        report.screenshots.push(await h.shot(`play-l${level}-night`));
        nightShot = true;
        log("night has fallen");
      }
      if (Date.now() - lastPeriodicShot > 60000) {
        lastPeriodicShot = Date.now();
        report.screenshots.push(await h.shot(`play-l${level}-t${Math.round((Date.now() - start) / 1000)}`));
      }
      if (s.botDone || s.botFailure || s.state === "Ending") {
        if (s.state === "Ending") {
          await h.page.waitForTimeout(4500);
          report.screenshots.push(await h.shot(`play-l${level}-ending`));
        }
        break;
      }
    }
    s = await h.status();
    const browserFps = summarizeFps((await h.rafSamples()).slice(rafFrom));
    const gameFps = summarizeFps(fpsSamples);
    report.levels[level] = { finalStatus: s, gameFps, browserFps, climbSeconds: Math.round((Date.now() - start) / 1000) };
    check(name("the world built is this level"), s.level === level, `level ${s.level}`);
    check(name("falling off an island triggers the long fall and returns the player"), s.botFallTest && s.falls >= 1, `falls ${s.falls}`);
    check(name("a tuft creature reacted to the player (fled from mining nearby)"), creatureScare, creatureScare ? "saw one flee" : "none fled");
    check(name("the autopilot reached the summit and the ending played"), s.state === "Ending" && s.summit,
      `play time ${Math.round(s.playTime)} s, mined ${s.mined}, placed ${s.placed}${s.botFailure ? ", failure: " + s.botFailure : ""}`);
    check(name("no rescue teleports were needed"), s.botTeleports === 0, `${s.botTeleports} teleports`);
    check(name("holds 60 fps (game counter)"), gameFps.p5 >= 55, `avg ${gameFps.avg}, 5th percentile ${gameFps.p5}, min ${gameFps.min}`);
    check(name("holds 60 fps (browser frames)"), browserFps.p5 >= 55, `avg ${browserFps.avg}, 5th percentile ${browserFps.p5}, min ${browserFps.min}`);
    return s;
  }

  try {
    let s = await h.waitFor((st) => st.state === "Title" && st.worldReady, 180000, "title screen");
    check("title screen loads with the world built", true, `${s.vertices} vertices`);
    report.screenshots.push(await h.shot("play-00-title"));
    await h.send("nopause");

    // Click the real "Begin level 1" button.
    await h.page.mouse.click(vp.width / 2 - 400 * scale, vp.height / 2 + 140 * scale);
    s = await h.waitFor((st) => st.state === "Playing", 15000, "the climb to begin after clicking the button").catch(() => null);
    check("clicking 'Begin level 1' starts level 1", !!s && s.level === 1, s ? `level ${s.level}` : "");
    if (!s) {
      await h.send("level 1");
      s = await h.waitFor((st) => st.state === "Playing", 15000, "playing state");
    }
    await h.page.waitForTimeout(2500);
    await h.send("nopause");
    await inputChecks(1);
    s = await climb(1);

    if (s.state === "Ending") {
      // Click the real "On to level 2" button: the scene reloads, builds level 2 and its climb begins.
      await h.page.mouse.click(vp.width / 2, vp.height - 110 * scale);
      const next = await h.waitFor((st) => st.state === "Playing" && st.worldReady && st.level === 2 && st.playTime < 30, 180000, "level 2 to begin").catch(() => null);
      check("'On to level 2' builds level 2 and begins its climb", !!next, next ? `${next.vertices} vertices` : "");
      if (next) {
        await h.page.waitForTimeout(2500);
        await h.send("nopause");
        report.screenshots.push(await h.shot("play-l2-00-start"));
        await inputChecks(2);
        s = await climb(2);
        if (s.state === "Ending") {
          // The last level has no next button: "Back to the title" sits right of centre.
          await h.page.mouse.click(vp.width / 2 + 230 * scale, vp.height - 110 * scale);
          const back = await h.waitFor((st) => st.state === "Title" && st.worldReady && st.playTime === 0, 180000, "title after the ending").catch(() => null);
          check("'Back to the title' reloads the title with the world rebuilt", !!back);
          if (back) {
            await h.page.waitForTimeout(2500);
            report.screenshots.push(await h.shot("play-back-to-title"));
          }
        }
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
