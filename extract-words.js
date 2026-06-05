#!/usr/bin/env node

const fs = require("fs");

const filePath = process.argv[2] || "oracle.json";
const cards = JSON.parse(fs.readFileSync(filePath, "utf8"));

const words = new Set();

function addWords(text) {
  if (!text) return;
  // Strip reminder text in parentheses, mana symbols like {W}, and punctuation,
  // then split on whitespace
  const cleaned = text
    .replace(/\([^)]*\)/g, " ")  // remove parenthetical reminder text
    .replace(/\{[^}]*\}/g, " ")  // remove mana/energy symbols
    .replace(/[^a-zA-Z\s'-]/g, " "); // keep letters, apostrophes, hyphens
  for (const word of cleaned.split(/\s+/)) {
    const w = word.replace(/^['-]+|['-]+$/g, "").toLowerCase();
    if (w.length > 0) words.add(w);
  }
}

for (const card of cards) {
  const faces = card.card_faces ?? [card];
  for (const face of faces) {
    addWords(face.name);
    addWords(face.type_line);
    addWords(face.oracle_text);
  }
}

const sorted = [...words].sort();
const outPath = "words.txt";
fs.writeFileSync(outPath, sorted.join("\n") + "\n");
console.log(`${sorted.length} unique words from ${cards.length} cards → ${outPath}`);
