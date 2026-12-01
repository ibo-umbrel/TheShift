// Scripted playtest in a headless browser.
// Part 1 drives the game with real keyboard and mouse events: start from the title, walk, jump,
// dig, place, pick a slot. Part 2 hands over to the in-game bot, which plays the whole route
// (gathering, bridging, stairs, a deliberate fall, the cave, the summit) through the same input code.
import path from "node:path";
import fs from "node:fs";
import { serve, launch, openGame, send, state, sleep, ensureOutput, rendererInfo, measureFps } from "./common.mjs";

const out = ensureOutput();
const server = await serve();
const { browser, page, log } = await launch();
const results = [];
function check(name, ok, detail = "") {
  results.push({ name, ok, detail });
  console.log(`${ok ? "PASS" : "FAIL"}  ${name}${detail ? "  — " + detail : ""}`);
}

try {
  await openGame(page);
  console.log("renderer:", await rendererInfo(page));
  await page.mouse.move(960, 540);

  // ---- Part 1: real input ----
  await page.keyboard.press("Enter");
  await page.waitForFunction(() => window.dawnState.phase === "Playing", null, { timeout: 15000, polling: 200 });
  check("title screen starts the game with Enter", true);
  await sleep(500);
  let s0 = await state(page);

  await page.keyboard.down("w");
  await sleep(1500);
  await page.keyboard.up("w");
  let s1 = await state(page);
  const walked = Math.hypot(s1.x - s0.x, s1.z - s0.z);
  check("W walks forward", walked > 2, `${walked.toFixed(2)} m`);

  // State is published every 250 ms, so sample the peak height over the whole jump.
  await page.keyboard.down("Space");
  let peak = s1.y;
  for (let i = 0; i < 8; i++) {
    await sleep(100);
    peak = Math.max(peak, (await state(page)).y);
  }
  await page.keyboard.up("Space");
  check("Space jumps", peak > s1.y + 0.5, `rose ${(peak - s1.y).toFixed(2)} m`);
  await sleep(800);

  // Look down at the ground in front and hold the left button to dig.
  s1 = await state(page);
  await send(page, "SetLook", `${s1.yaw},-62`);
  await sleep(150);
  await page.mouse.down({ button: "left" });
  await sleep(1600);
  await page.mouse.up({ button: "left" });
  await sleep(600);
  let s2 = await state(page);
  check("holding left click digs a block into the hotbar", s2.mined >= 1 && s2.blocks >= 1, `mined ${s2.mined}, holding ${s2.blocks}`);
  await page.screenshot({ path: path.join(out, "play-dig.png") });

  await send(page, "SetLook", `${s1.yaw},-40`);
  await sleep(150);
  await page.mouse.click(960, 540, { button: "right" });
  await sleep(600);
  let s3 = await state(page);
  check("right click places the selected block", s3.placed === s2.placed + 1 && s3.blocks === s2.blocks - 1, `placed ${s3.placed}, holding ${s2.blocks} -> ${s3.blocks}`);

  await page.keyboard.press("3");
  await sleep(200);
  let s4 = await state(page);
  check("number keys choose a hotbar slot", s4.selected === 2, `selected slot ${s4.selected + 1}`);
  await page.keyboard.press("1");

  const playFps = await measureFps(page, 5);
  check("frame rate while playing holds 60", playFps.fps >= 58, `${playFps.fps.toFixed(1)} fps, p95 ${playFps.p95FrameMs.toFixed(1)} ms`);
  await page.screenshot({ path: path.join(out, "play-start.png") });

  // ---- Part 2: the bot plays to the summit ----
  await send(page, "RunBot", "full");
  const started = Date.now();
  let lastShot = 0;
  let shotIndex = 0;
  let sawFall = false;
  let lastStatus = "";
  const fpsSamples = [];
  while (Date.now() - started < 20 * 60 * 1000) {
    await sleep(1000);
    const s = await state(page);
    fpsSamples.push(s.fps);
    if (s.botStatus !== lastStatus) {
      console.log(`  [${((Date.now() - started) / 1000).toFixed(0)}s] ${s.botStatus}  y=${s.y.toFixed(1)} blocks=${s.blocks} mined=${s.mined} placed=${s.placed} fps=${s.fps.toFixed(0)}`);
      lastStatus = s.botStatus;
    }
    if (s.falling && !sawFall) {
      sawFall = true;
      await page.screenshot({ path: path.join(out, "play-falling.png") });
    }
    if (Date.now() - lastShot > 30000) {
      lastShot = Date.now();
      await page.screenshot({ path: path.join(out, `play-progress-${String(shotIndex++).padStart(2, "0")}.png`) });
    }
    if (s.phase === "Ending") {
      await sleep(9000);
      await page.screenshot({ path: path.join(out, "play-ending.png") });
    }
    if (!s.bot && s.botResult && s.botResult !== "running") break;
  }

  const end = await state(page);
  check("bot reached the summit and triggered the ending", end.botResult === "success" && end.phase === "Ending", `${end.botResult}, ${end.botStatus}`);
  check("falling off an island is a long fall that returns you safely", end.botFallTested === true, `falls ${end.falls}`);
  check("blocks were mined and placed to bridge the gaps", end.mined > 20 && end.placed > 20, `mined ${end.mined}, placed ${end.placed} (aimed ${end.botAimedPlacements}, direct ${end.botFallbackPlacements})`);
  const sorted = fpsSamples.filter((v) => v > 0).sort((a, b) => a - b);
  const p5 = sorted[Math.floor(sorted.length * 0.05)] || 0;
  check("frame rate over the whole climb", p5 >= 55, `median ${sorted[Math.floor(sorted.length / 2)]?.toFixed(1)}, 5th percentile ${p5.toFixed(1)}`);
  check("no errors logged by the game", end.errors === 0, end.lastError);
  const consoleErrors = log.filter((l) => l.type === "error" || l.type === "pageerror");
  check("no errors in the browser console", consoleErrors.length === 0, consoleErrors.slice(0, 5).map((e) => e.text).join(" | "));
  console.log(`play time in game: ${end.playTime.toFixed(0)} s`);
} catch (e) {
  check("playtest ran without crashing", false, String(e));
  await page.screenshot({ path: path.join(out, "play-crash.png") }).catch(() => {});
} finally {
  fs.writeFileSync(path.join(out, "playtest-results.json"), JSON.stringify(results, null, 2));
  fs.writeFileSync(path.join(out, "browser-console.log"), log.map((l) => `${l.type}: ${l.text}`).join("\n"));
  await browser.close();
  server.close();
  const failed = results.filter((r) => !r.ok).length;
  console.log(failed ? `${failed} check(s) failed` : "all checks passed");
  process.exitCode = failed ? 1 : 0;
}
