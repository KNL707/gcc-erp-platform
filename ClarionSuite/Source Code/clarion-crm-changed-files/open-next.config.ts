import { defineCloudflareConfig } from "@opennextjs/cloudflare";

// Default config — no KV/R2 incremental cache override configured yet.
// Add one (see https://opennext.js.org/cloudflare/caching) if ISR/full-route
// caching becomes important; this site is currently all static + a couple
// of dynamic API routes, so the default is fine to start with.
export default defineCloudflareConfig();
