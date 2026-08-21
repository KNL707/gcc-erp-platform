import { promises as fs } from "fs";
import path from "path";
import { randomUUID } from "crypto";
import type { DemoRequestPayload } from "./email";

const DATA_DIR = path.join(process.cwd(), "data");
const DATA_FILE = path.join(DATA_DIR, "demo-requests.json");

// Cloudflare Workers (the workerd runtime) sets navigator.userAgent to this
// exact string — it's the documented way to detect "running on Workers" at
// runtime, since Workers has no persistent filesystem for fs.writeFile to
// target.
const isCloudflareWorkers =
  typeof navigator !== "undefined" && navigator.userAgent === "Cloudflare-Workers";

export type StoredDemoRequest = DemoRequestPayload & {
  id: string;
  receivedAt: string;
};

/**
 * Interim lead storage until DEVELOPMENT.md's database layer (roadmap
 * "Development sequence" item 5) lands. Appends each submission to a local
 * JSON file so a request is never lost even if the notification email fails.
 *
 * LIMITATION: this only works when the app runs somewhere with a persistent,
 * writable filesystem (e.g. your own server, or locally via `npm run dev` /
 * `npm run start`). It will NOT persist on serverless/edge hosts — Vercel's
 * serverless functions have an ephemeral filesystem per invocation, and
 * Cloudflare Workers has no filesystem at all. On Workers this throws
 * immediately with a clear message instead of failing with a confusing
 * fs error; app/api/demo-request/route.ts already treats a storage failure
 * as non-fatal as long as the notification email succeeds, so a demo
 * request submitted on Workers today still reaches you by email — it's
 * only the local-disk backup copy that's unavailable there.
 *
 * Replace this with a Cloudflare KV, D1, or R2-backed store (see
 * https://opennext.js.org/cloudflare/caching and Cloudflare's bindings
 * docs) before treating Workers as the primary deployment target long-term.
 */
export async function saveDemoRequest(payload: DemoRequestPayload): Promise<StoredDemoRequest> {
  if (isCloudflareWorkers) {
    throw new Error(
      "saveDemoRequest: local file storage is unavailable on Cloudflare Workers (no filesystem). " +
        "Configure a KV/D1/R2-backed store instead — see the comment above this function."
    );
  }

  await fs.mkdir(DATA_DIR, { recursive: true });

  const record: StoredDemoRequest = {
    ...payload,
    id: randomUUID(),
    receivedAt: new Date().toISOString()
  };

  let existing: StoredDemoRequest[] = [];
  try {
    const raw = await fs.readFile(DATA_FILE, "utf-8");
    existing = JSON.parse(raw) as StoredDemoRequest[];
  } catch {
    // File doesn't exist yet (first-ever request) or is empty — start fresh.
  }

  existing.push(record);
  await fs.writeFile(DATA_FILE, JSON.stringify(existing, null, 2), "utf-8");

  return record;
}
