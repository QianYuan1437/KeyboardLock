import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { setTimeout as delay } from 'node:timers/promises';

const profile = await mkdtemp(path.join(tmpdir(), 'keyboardlock-site-'));
const edge = path.join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe');
const browser = spawn(edge, ['--headless', '--disable-gpu', '--no-first-run',
  '--disable-background-networking', '--remote-debugging-port=0', '--user-data-dir=' + profile,
  pathToFileURL(path.resolve('docs/index.html')).href], { windowsHide: true, stdio: 'ignore' });
const exited = once(browser, 'exit');
try {
  let tab;
  for (let attempt = 0; attempt < 100; attempt++) {
    try {
      const port = (await readFile(path.join(profile, 'DevToolsActivePort'), 'utf8')).split('\n')[0];
      const targets = await (await fetch('http://127.0.0.1:' + port + '/json/list')).json();
      tab = targets.find(t => t.type === 'page' && t.url.startsWith('file:'));
      if (tab) break;
    } catch { /* Browser startup. */ }
    await delay(100);
  }
  assert.ok(tab, 'site opened');
  const socket = new WebSocket(tab.webSocketDebuggerUrl);
  await once(socket, 'open');
  let seq = 0;
  const replies = new Map();
  socket.onmessage = ({ data }) => {
    const msg = JSON.parse(data);
    replies.get(msg.id)?.(msg);
    replies.delete(msg.id);
  };
  function call(method, params = {}) {
    return new Promise((resolve, reject) => {
      const id = ++seq;
      replies.set(id, msg => msg.error ? reject(Error(msg.error.message)) : resolve(msg.result));
      socket.send(JSON.stringify({ id, method, params }));
    });
  }
  const js = async expression => (await call('Runtime.evaluate', { expression, returnByValue: true })).result.value;
  // DevTools can expose the file tab before its script or icon has loaded.
  const loaded = 'location.protocol === "file:" && document.readyState === "complete"';
  for (let attempt = 0; attempt < 100; attempt++) {
    if (await js(loaded)) break;
    await delay(50);
  }
  assert.ok(await js(loaded), 'page and subresources loaded');
  for (const width of [320, 920]) {
    await call('Emulation.setDeviceMetricsOverride', { width, height: 740, deviceScaleFactor: 1, mobile: false });
    assert.ok(await js('document.documentElement.scrollWidth <= innerWidth'), 'no overflow at ' + width);
    assert.equal(await js('document.querySelector(".brand img").naturalWidth'), 96);
  }
  assert.equal(await js('document.querySelectorAll(".keys i").length'), 54);
  await js('document.querySelector("#switch").focus()');
  for (const type of ['keyDown', 'keyUp']) {
    await call('Input.dispatchKeyEvent', { type, key: ' ', code: 'Space', windowsVirtualKeyCode: 32 });
  }
  assert.equal(await js('document.querySelector("#switch").getAttribute("aria-checked")'), 'true');
  await js('document.querySelector("#switch").click()');
  assert.equal(await js('document.querySelector("#state").textContent'), '可正常输入');
  const shot = await call('Page.captureScreenshot');
  await writeFile('build/pages.png', Buffer.from(shot.data, 'base64'));
  console.log('Pages layout, image, keyboard toggle and mouse restore passed.');
  await call('Browser.close').catch(() => {});
  socket.close();
} finally {
  if (browser.exitCode === null) browser.kill();
  await exited;
  await rm(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
