// Serves the WebGL build locally so the game can be played offline in any browser:
//   node Tools/playtest/serve.mjs   then open http://127.0.0.1:8765
import { serve } from "./common.mjs";

const port = Number(process.env.PORT || 8765);
await serve(port);
console.log(`Dawnreach is running at http://127.0.0.1:${port}  (Ctrl+C to stop)`);
