// Takes beauty screenshots from several places in the world, in a headless browser.
import path from "node:path";
import { serve, launch, openGame, send, state, sleep, ensureOutput, rendererInfo, measureFps } from "./common.mjs";

const shots = process.argv.slice(2).length ? process.argv.slice(2) : ["vista", "start", "waterfall", "cave", "whale", "dusk", "night", "summit"];

const server = await serve();
const { browser, page, log } = await launch();
const out = ensureOutput();
try {
  const first = await openGame(page);
  console.log("renderer:", await rendererInfo(page));
  console.log("load seconds:", first.loadSeconds);
  await sleep(3000);
  await page.screenshot({ path: path.join(out, "title.png") });
  console.log("title fps:", JSON.stringify(await measureFps(page, 4)));
  for (const name of shots) {
    await send(page, "CameraShot", name);
    await sleep(2500);
    await page.screenshot({ path: path.join(out, `shot-${name}.png`) });
    const s = await state(page);
    console.log(`shot ${name}: fps ${s.fps.toFixed(1)}`);
  }
  const s = await state(page);
  console.log("errors in game log:", s.errors, s.lastError);
  const problems = log.filter((l) => l.type === "error" || l.type === "pageerror");
  console.log("browser console errors:", problems.length);
  for (const p of problems.slice(0, 20)) console.log("  ", p.text);
} finally {
  await browser.close();
  server.close();
}
