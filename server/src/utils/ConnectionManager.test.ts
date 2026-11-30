import assert from "node:assert/strict";
import { after, before, describe, it } from "node:test";
import { WebSocket } from "ws";
import { AutoCadConnectionManager } from "./ConnectionManager.js";

async function waitFor(predicate: () => boolean): Promise<void> {
  const deadline = Date.now() + 2000;
  while (!predicate()) {
    if (Date.now() > deadline) {
      throw new Error("timed out waiting for condition");
    }
    await new Promise((resolve) => setTimeout(resolve, 10));
  }
}

describe("AutoCadConnectionManager", () => {
  const manager = new AutoCadConnectionManager();
  let port = 0;

  before(async () => {
    port = await manager.start(0);
  });

  after(async () => {
    await manager.close();
  });

  it("correlates a request id with the result", async () => {
    const client = new WebSocket(`ws://127.0.0.1:${port}`);
    await new Promise<void>((resolve, reject) => {
      client.once("open", () => resolve());
      client.once("error", reject);
    });
    await waitFor(() => manager.isConnected);

    const pending = manager.send("autocad.ping");
    const raw = await new Promise<string>((resolve) => {
      client.once("message", (data) => resolve(data.toString()));
    });
    const request = JSON.parse(raw) as { id: string; method: string };
    client.send(JSON.stringify({ jsonrpc: "2.0", id: request.id, result: { pong: true } }));

    assert.deepEqual(await pending, { pong: true });
    assert.equal(request.method, "autocad.ping");
    client.close();
    await waitFor(() => !manager.isConnected);
  });

  it("rejects pending calls when the socket closes", async () => {
    const client = new WebSocket(`ws://127.0.0.1:${port}`);
    await new Promise<void>((resolve, reject) => {
      client.once("open", () => resolve());
      client.once("error", reject);
    });
    await waitFor(() => manager.isConnected);

    const pending = manager.send("autocad.ping");
    await new Promise<string>((resolve) => {
      client.once("message", (data) => resolve(data.toString()));
    });
    client.close();

    await assert.rejects(pending, /AutoCAD disconnected/);
    assert.equal(manager.pendingCount, 0);
  });

  it("reports that AutoCAD is not connected", async () => {
    await assert.rejects(manager.send("autocad.ping"), /AutoCAD is not connected\./);
  });

  it("drops a timed out request so a late response is ignored", async () => {
    const client = new WebSocket(`ws://127.0.0.1:${port}`);
    await new Promise<void>((resolve, reject) => {
      client.once("open", () => resolve());
      client.once("error", reject);
    });
    await waitFor(() => manager.isConnected);

    const pending = manager.send("autocad.getVersion", undefined, 40);
    const raw = await new Promise<string>((resolve) => {
      client.once("message", (data) => resolve(data.toString()));
    });
    const request = JSON.parse(raw) as { id: string };
    await assert.rejects(pending, /timed out/);
    assert.equal(manager.pendingCount, 0);

    client.send(JSON.stringify({ jsonrpc: "2.0", id: request.id, result: { release: "2024" } }));
    await new Promise((resolve) => setTimeout(resolve, 30));
    assert.equal(manager.pendingCount, 0);
    client.close();
  });
});
