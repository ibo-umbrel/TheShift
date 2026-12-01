// Minimal static file server for the web build (no internet needed).
// Usage: node serve.js [folder] [port]
const http = require("http");
const fs = require("fs");
const path = require("path");

const root = path.resolve(process.argv[2] || path.join(__dirname, "..", "..", "Builds", "Web"));
const port = Number(process.argv[3] || 8765);

const types = {
  ".html": "text/html; charset=utf-8",
  ".js": "application/javascript",
  ".wasm": "application/wasm",
  ".data": "application/octet-stream",
  ".json": "application/json",
  ".png": "image/png",
  ".ico": "image/x-icon",
  ".css": "text/css"
};

function createServer() {
  return http.createServer((req, res) => {
    const urlPath = decodeURIComponent(req.url.split("?")[0]);
    let file = path.join(root, urlPath === "/" ? "index.html" : urlPath);
    if (!file.startsWith(root)) {
      res.writeHead(403);
      res.end();
      return;
    }
    fs.stat(file, (err, stat) => {
      if (err || !stat.isFile()) {
        res.writeHead(404);
        res.end("not found");
        return;
      }
      res.writeHead(200, {
        "Content-Type": types[path.extname(file)] || "application/octet-stream",
        "Content-Length": stat.size,
        "Cache-Control": "no-store"
      });
      fs.createReadStream(file).pipe(res);
    });
  });
}

module.exports = { createServer, root, port };

if (require.main === module) {
  createServer().listen(port, () => console.log(`Serving ${root} at http://localhost:${port}/`));
}
