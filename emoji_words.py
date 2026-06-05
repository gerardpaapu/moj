#!/usr/bin/env python3
"""Map each emoji to its most-distinctive matching word from words.txt."""

from collections import defaultdict
import emoji

STOPWORDS = {
    "a", "an", "the", "and", "or", "of", "in", "on", "at", "to", "for",
    "with", "by", "from", "as", "is", "it", "its", "be", "up",
}

with open("words.txt") as f:
    wordlist = {line.strip().lower() for line in f if line.strip()}

# First pass: collect matched words per emoji
matches = {}
for char, data in emoji.EMOJI_DATA.items():
    name = data.get("en", "")
    clean = name.strip(":").replace("_", " ").replace("-", " ")
    name_words = {w.lower() for w in clean.split() if len(w) > 1 and w.lower() not in STOPWORDS}
    matched = name_words & wordlist
    if matched:
        matches[char] = (clean, matched)

# Build word -> count of emoji it matched
word_emoji_count = defaultdict(int)
for char, (name, words) in matches.items():
    for w in words:
        word_emoji_count[w] += 1

# Second pass: pick the rarest matching word for each emoji
results = []
for char, (name, words) in matches.items():
    best = min(words, key=lambda w: word_emoji_count[w])
    results.append((char, name, best, word_emoji_count[best]))

# Third pass: for each word claimed by multiple emoji, keep the one with the shortest name
word_to_candidates = defaultdict(list)
for char, name, word, count in results:
    word_to_candidates[word].append((char, name, count))

final = {}
for word, candidates in word_to_candidates.items():
    best_char, best_name, best_count = min(candidates, key=lambda x: len(x[1]))
    final[best_char] = (best_name, word, best_count)

final_results = sorted(final.items(), key=lambda x: x[1][0])

print("emoji\tname\tword\tcount")
for char, (name, word, count) in final_results:
    print(f"{char}\t{name}\t{word}\t{count}")

print(f"\n{len(final_results)} emoji mapped", flush=True)
