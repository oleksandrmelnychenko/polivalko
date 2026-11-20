const { spawn } = require("node:child_process");

const children = [];
function start(program, args, cwd, env) {
  const child = spawn(program, args, { cwd, env, stdio: "inherit" });
  children.push(child);
  child.once("error", error => { console.error(error.message); stop(1); });
  child.once("exit", code => stop(code ?? 1));
}
let stopping = false;
function stop(code) {
  if (stopping) return;
  stopping = true;
  for (const child of children) child.kill("SIGTERM");
  process.exitCode = code;
}
process.on("SIGTERM", () => stop(0));
process.on("SIGINT", () => stop(0));

const shared = { PATH: process.env.PATH, HOME: "/tmp", NODE_ENV: "production", SITE_URL: process.env.SITE_URL };
start("/opt/analytics/bin/gunicorn", [
  "--bind", "127.0.0.1:5081", "--workers", "2", "--timeout", "60", "--no-control-socket",
  "product_analytics.app:app",
], "/srv/analytics", { PATH: process.env.PATH, HOME: "/tmp", PYTHONDONTWRITEBYTECODE: "1" });
start("sh", ["/srv/launch/backend.sh", "PoliValko.Api.dll"], "/srv/api", {
  ...process.env, ASPNETCORE_URLS: "http://127.0.0.1:5080",
  ASPNETCORE_FORWARDEDHEADERS_ENABLED: "true",
  ProductAnalytics__BaseUrl: "http://127.0.0.1:5081",
  BusinessAnalytics__BaseUrl: process.env.BUSINESS_ANALYTICS_URL,
  Web__RevalidateUrl: "http://127.0.0.1:3000/internal/revalidate",
});
start("node", ["server.js"], "/srv/shop/apps/shop", {
  ...shared, HOSTNAME: "127.0.0.1", PORT: "3000", API_INTERNAL_URL: "http://127.0.0.1:5080",
  REVALIDATE_SECRET: process.env.Web__RevalidateSecret, NEXT_TELEMETRY_DISABLED: "1",
});
async function waitForServices() {
  for (let attempt = 0; attempt < 120 && !stopping; attempt++) {
    try {
      const checks = await Promise.all([
        fetch("http://127.0.0.1:5080/health/live", { signal: AbortSignal.timeout(1000) }),
        fetch("http://127.0.0.1:5081/health/live", { signal: AbortSignal.timeout(1000) }),
        fetch("http://127.0.0.1:3000/robots.txt", { signal: AbortSignal.timeout(1000) }),
      ]);
      if (checks.every(response => response.ok)) return;
    } catch { /* The processes are still opening their listeners. */ }
    await new Promise(resolve => setTimeout(resolve, 250));
  }
  throw new Error("Application startup did not complete");
}

waitForServices().then(() => {
  start("caddy", ["run", "--config", "/srv/launch/Caddyfile", "--adapter", "caddyfile"], "/tmp", {
    ...shared, PORT: process.env.PORT || "8080", XDG_CONFIG_HOME: "/tmp", XDG_DATA_HOME: "/tmp",
    CONSOLE_ALLOWED_IPS: process.env.CONSOLE_ALLOWED_IPS || "127.0.0.1/32",
  });
}).catch(error => { console.error(error.message); stop(1); });
