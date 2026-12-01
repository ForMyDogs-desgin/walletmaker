import { createWallet, isValidPhrase, addressFor } from "./wallet.js";

// Wallets live only in this page's memory. Nothing is written to browser storage
// and nothing is sent anywhere. An address is shown only once its seed phrase has
// been saved or written down, so nobody can fund a wallet they are about to lose.

const $ = (id) => document.getElementById(id);
const MAX_BATCH = 100;

let wallets = []; // [{ name, address, phrase, safe, coin }], newest first. coin is "btc" or "eth", or missing for Solana
const autoNumbers = { "Solana Wallet": 0, "Bitcoin Wallet": 0, "Ethereum Wallet": 0 };
const usedNames = new Set(); // every name this session, kept even after the list is cleared
let busy = false;

// ---------- helpers ----------

function say(text, isError = false) {
  $("status").textContent = text;
  $("status").classList.toggle("error", isError);
}

// One action at a time, so a double click cannot do something twice.
async function run(action) {
  if (busy) return;
  busy = true;
  const buttons = [...document.querySelectorAll("button")].filter((b) => !b.disabled);
  for (const b of buttons) b.disabled = true;
  try {
    await action();
  } catch (e) {
    say(e && e.message ? e.message : "Something went wrong.", true);
  } finally {
    for (const b of buttons) b.disabled = false;
    busy = false;
  }
}

// Cuts without leaving half of an emoji behind.
const cut = (s, n) => s.slice(0, n).replace(/[\uD800-\uDBFF]$/, "").trim();
const cleanName = (s) => cut(String(s ?? "").replace(/[\s\p{C}]+/gu, " ").trim(), 40);
// Two names are the same if they differ only in capitals or in look-alike forms of a character.
const nameKey = (s) => s.normalize("NFKC").toLowerCase();

// The name itself if it is free, or else the first free "Name (2)", "Name (3)"...
function freeName(name, taken) {
  for (let n = 1; ; n++) {
    const end = n === 1 ? "" : ` (${n})`;
    const tryName = cut(name, 40 - end.length) + end;
    if (!taken.has(nameKey(tryName))) return tryName;
  }
}
const plural = (n) => `${n} ${n === 1 ? "wallet" : "wallets"}`;
const unsafeCount = () => wallets.filter((w) => !w.safe).length;

const wordCount = () => Number(document.querySelector('input[name="words"]:checked')?.value);
const COINS = { btc: "Bitcoin", eth: "Ethereum" };
const coinName = ({ coin }) => COINS[coin] ?? "Solana";
const minutesFor = (w) => (w.phrase.split(" ").length > 12 ? 4 : 2); // 24 words take longer to write down

async function checkPhrase(w) {
  if (!(await isValidPhrase(w.phrase)) || (await addressFor(w.phrase, w.coin)) !== w.address) {
    throw new Error(`The seed phrase for ${w.name} does not match its address. Do not use this wallet.`);
  }
}

// ---------- screen ----------

function render() {
  const list = $("list");
  list.replaceChildren();
  for (const w of wallets) {
    const li = $("walletRow").content.cloneNode(true).querySelector("li");
    li.querySelector(".name").textContent = w.name;
    li.querySelector(".coin").textContent = coinName(w);
    if (w.coin) li.querySelector(".coin").classList.add(w.coin);
    li.querySelector(".address").textContent = w.safe ? w.address : "";
    li.querySelector(".pending").hidden = w.safe;
    li.querySelector(".copy").hidden = !w.safe;
    li.querySelector(".copy").addEventListener("click", () =>
      run(async () => {
        await navigator.clipboard.writeText(w.address);
        say(`Copied the ${coinName(w)} address of ${w.name}.`);
      }));
    li.querySelector(".reveal").addEventListener("click", () => run(() => reveal(w)));
    list.append(li);
  }
  const unsafe = unsafeCount();
  $("unsaved").hidden = unsafe === 0;
  $("unsaved").textContent = `${plural(unsafe)} not saved yet. Closing this tab erases ${unsafe === 1 ? "it" : "them"}.`;
  $("empty").hidden = wallets.length > 0;
  $("clearBtn").hidden = wallets.length === 0;
}

$("startBtn").addEventListener("click", () => {
  $("intro").hidden = true;
  $("home").hidden = false;
  render();
  $("newName").focus();
});

// ---------- making and saving ----------

// Solana Wallet 1, Solana Wallet 2... and the same for Bitcoin and Ethereum, skipping any that were typed already.
function autoName(coin) {
  const base = `${coinName({ coin })} Wallet`;
  do autoNumbers[base] += 1;
  while (usedNames.has(nameKey(`${base} ${autoNumbers[base]}`)));
  const name = `${base} ${autoNumbers[base]}`;
  usedNames.add(nameKey(name));
  return name;
}

// Every wallet, for any coin, gets a new seed phrase of its own.
async function makeMany(coin) {
  const count = Number($("manyCount").value);
  if (!Number.isInteger(count) || count < 1 || count > MAX_BATCH) throw new Error(`Choose a whole number from 1 to ${MAX_BATCH}.`);
  const words = wordCount(); // read once, so every wallet in the batch is the same length
  const batch = [];
  for (let i = 0; i < count; i++) {
    if (i % 10 === 0) say(`Making ${plural(count)}... ${i} done`);
    batch.push(await createWallet(words, coin));
  }
  for (const wallet of batch) wallets.unshift({ name: autoName(coin), ...wallet, safe: false });
  render();
  const long = words === 24;
  const what = plural(count).replace(" ", ` ${coinName({ coin })} `);
  say(count === 1 ? `Made ${wallets[0].name}${long ? " (24 words)" : ""}.` : `Made ${what}${long ? " (24 words each)" : ""}: ${wallets[count - 1].name} to ${wallets[0].name}.`);
}

async function makeOne(coin) {
  const words = wordCount();
  const wallet = await createWallet(words, coin);
  const typed = cleanName($("newName").value);
  const name = typed ? freeName(typed, usedNames) : autoName(coin);
  usedNames.add(nameKey(name));
  wallets.unshift({ name, ...wallet, safe: false });
  $("newName").value = "";
  render();
  const long = words === 24 ? " (24 words)" : "";
  say(typed && name !== typed ? `Made ${name}${long}, because that name was already used.` : `Made ${name}${long}.`);
}

$("manyForm").addEventListener("submit", (e) => {
  e.preventDefault();
  run(() => makeMany());
});
$("newForm").addEventListener("submit", (e) => {
  e.preventDefault();
  run(() => makeOne());
});
$("manyBtcBtn").addEventListener("click", () => run(() => makeMany("btc")));
$("newBtcBtn").addEventListener("click", () => run(() => makeOne("btc")));
$("manyEthBtn").addEventListener("click", () => run(() => makeMany("eth")));
$("newEthBtn").addEventListener("click", () => run(() => makeOne("eth")));

// Resolves with the finished download, or rejects if it was cancelled or failed.
function finished(id) {
  return new Promise((resolve, reject) => {
    const check = async () => {
      const [item] = await chrome.downloads.search({ id });
      if (!item || item.state === "interrupted") {
        stop();
        reject(new Error("The file was not saved, so nothing changed. Try again."));
      } else if (item.state === "complete") {
        stop();
        resolve(item);
      }
    };
    const onChanged = (change) => change.id === id && check();
    const timer = setInterval(check, 500);
    const stop = () => {
      clearInterval(timer);
      chrome.downloads.onChanged.removeListener(onChanged);
    };
    chrome.downloads.onChanged.addListener(onChanged);
    check();
  });
}

$("saveBtn").addEventListener("click", () =>
  run(async () => {
    if (!wallets.length) throw new Error("There are no wallets to save yet.");
    const saving = [...wallets].reverse(); // in the order they were made
    for (const w of saving) await checkPhrase(w);
    const text = [
      "PRIVATE: anyone who reads the seed phrases below can take everything in these wallets.",
      "",
      ...saving.map((w) => `${w.name}\r\n${coinName(w)} address: ${w.address}\r\nSeed phrase: ${w.phrase}\r\n`),
    ].join("\r\n");
    const file = new Blob(["﻿" + text], { type: "text/plain" });
    const url = URL.createObjectURL(file);
    say("Saving...");
    try {
      // The time in the name keeps every save separate, so no file is ever replaced.
      const stamp = new Date().toISOString().slice(0, 23).replace(/[T:.]/g, "-");
      const filename = `wallets-PRIVATE-${stamp}.txt`;
      const id = await chrome.downloads
        .download({ url, filename, conflictAction: "uniquify" })
        .catch(() => Promise.reject(new Error("The file was not saved, so nothing changed. Try again.")));
      const item = await finished(id);
      if (item.fileSize !== file.size || item.exists === false) {
        throw new Error("The saved file is not complete, so nothing changed. Try again.");
      }
      for (const w of saving) w.safe = true;
      render();
      say(`Saved ${plural(saving.length)} to ${item.filename}. Open it and check, then move it somewhere offline.`);
    } finally {
      URL.revokeObjectURL(url);
    }
  }));

// ---------- seed phrase ----------

let showing = null;
let revealTimer = 0;

for (const d of document.querySelectorAll("dialog")) {
  for (const b of d.querySelectorAll("[data-close]")) b.addEventListener("click", () => d.close());
}

function hidePhrase() {
  clearTimeout(revealTimer);
  showing = null;
  $("words").replaceChildren();
  $("revealAddress").textContent = "";
}
$("revealDlg").addEventListener("close", hidePhrase);

async function reveal(w) {
  await checkPhrase(w);
  hidePhrase();
  showing = w;
  $("revealTitle").textContent = w.name;
  for (const word of w.phrase.split(" ")) {
    const li = document.createElement("li");
    li.textContent = word;
    $("words").append(li);
  }
  $("revealAddress").textContent = w.safe ? w.address : "";
  $("useText").textContent = w.coin === "btc"
    ? "To use it, import this seed phrase into a Bitcoin wallet app. If it asks for a type, choose Native SegWit (BIP84). Before sending money, check that the app shows this address:"
    : w.coin === "eth"
    ? "To use it, import this seed phrase into an Ethereum wallet app, such as MetaMask or Phantom. Before sending money, check that the app shows this address:"
    : "To use it, import this seed phrase into a Solana wallet app. Before sending money, check that the app shows this address:";
  $("writeDown").hidden = w.safe;
  $("useIt").hidden = !w.safe;
  $("revealDlg").showModal();
  $("hideMinutes").textContent = minutesFor(w);
  revealTimer = setTimeout(() => $("revealDlg").close(), minutesFor(w) * 60_000);
}

$("wroteBtn").addEventListener("click", () => {
  if (busy || !showing) return;
  showing.safe = true;
  $("revealAddress").textContent = showing.address;
  $("writeDown").hidden = true;
  $("useIt").hidden = false;
  render();
});

// ---------- clearing and closing ----------

$("clearBtn").addEventListener("click", () => {
  if (busy) return;
  const unsafe = unsafeCount();
  $("clearText").textContent = unsafe
    ? `${plural(unsafe)} not saved or written down will be lost for good.`
    : "Make sure you can open your saved file or read your written words. The list cannot be brought back.";
  $("clearDlg").showModal();
});

$("clearYes").addEventListener("click", () => {
  if (busy) return;
  wallets = [];
  $("clearDlg").close();
  render();
  say("List cleared.");
});

addEventListener("beforeunload", (e) => {
  if (unsafeCount()) e.preventDefault();
});
// Never come back from the browser's page cache with old wallets on screen.
addEventListener("pageshow", (e) => e.persisted && location.reload());

$("startBtn").disabled = false;

// Ask the browser not to unload this tab to save memory while it is in the background.
chrome.tabs.getCurrent().then((tab) => tab && chrome.tabs.update(tab.id, { autoDiscardable: false })).catch(() => {});
