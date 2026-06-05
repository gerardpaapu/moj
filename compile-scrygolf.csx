#!/usr/bin/env dotnet-script
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// 1. Path to the ICU library
string filePath = "/usr/lib/x86_64-linux-gnu/libicuuc.so.74";

// 2. Load the library dynamically into the process
if (!NativeLibrary.TryLoad(filePath, out IntPtr icuHandle))
{
    Console.WriteLine($"Error: Failed to load library at {filePath}");
    return;
}

// 3. Extract the version suffix (e.g., "/.../libicuuc.so.74" -> "_74")
string versionSuffix = "";
int soIndex = filePath.IndexOf(".so.");
if (soIndex != -1)
{
    string ver = filePath.Substring(soIndex + 4);
    string majorVersion = ver.Split('.')[0];
    versionSuffix = "_" + majorVersion;
}

// 4. Resolve the symbol name (accounts for ICU symbol renaming)
IntPtr charNamePtr = IntPtr.Zero;
string[] symbolNames = new[] { "u_charName", $"u_charName{versionSuffix}" };
foreach (var sym in symbolNames)
{
    if (NativeLibrary.TryGetExport(icuHandle, sym, out charNamePtr))
    {
        break;
    }
}

if (charNamePtr == IntPtr.Zero)
{
    Console.WriteLine("Error: Could not resolve the u_charName symbol inside ICU.");
    return;
}

// 5. Instantiate our delegate mapping to the native function pointer
var u_charName = Marshal.GetDelegateForFunctionPointer<u_charNameDelegate>(charNamePtr);

// 5b. Creature types (from Scryfall) that have a matching emoji (any word of ICU name)
var creatureTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "alien", "angel",
    "badger", "balloon", "bat", "bear", "beaver", "bird", "bison", "boar",
    "camel", "cat", "chicken", "child", "clown", "crab", "crocodile",
    "dog", "dolphin", "donkey", "dragon",
    "egg", "elephant", "elf", "eye",
    "fish", "fox", "frog",
    "goat", "goblin", "hamster", "horse",
    "imp",
    "jellyfish", "knight",
    "lizard", "moose", "mouse",
    "ninja", "octopus", "ogre", "otter", "ox", "oyster",
    "penguin", "plant", "rabbit", "raccoon", "rat", "robot",
    "scorpion", "shark", "sheep", "skunk", "sloth", "snake", "soldier", "spider", "spirit", "sponge", "squid",
    "tiger", "troll", "turtle",
    "unicorn", "vampire",
    "whale", "wolf", "worm", "zombie",
};

bool IsEmoji(int cp) =>
    (cp >= 0x1F300 && cp <= 0x1F9FF) || // Misc Symbols, Pictographs, Emoticons, Transport, etc.
    (cp >= 0x1FA00 && cp <= 0x1FAFF) || // Chess Symbols, Symbols Extended-A
    (cp >= 0x2600  && cp <= 0x27BF)  || // Misc Symbols, Dingbats
    (cp >= 0x1F1E0 && cp <= 0x1F1FF) || // Regional indicators (flags)
    cp == 0xFE0F  ||                     // Variation selector-16 (emoji presentation)
    cp == 0x200D;                        // Zero-width joiner

// 5c. Year-range helpers
string ExpandYear(string yy) => (int.Parse(yy) >= 30 ? "19" : "20") + yy;
var yearTokenRe = new Regex(@"(\d{2}-\d{2}|\d{2}-|-\d{2})");

// Token types
enum TokenType
{
    Text,
    GroupJoin,      // .
    NorJoin,        // ↓
    Negate,         // 🚫
    ArtSearch,      // 🖼️
    TypeSlug,       // 🐌
    ColorRed, ColorGreen, ColorWhite, ColorBlack, ColorBlue,
    CreatureType,   // Value = type name, e.g. "wolf"
    UnknownEmoji,   // Value = first word of ICU name, lowercased
    YearRange,      // Value = "YYYY YYYY"
    YearFrom,       // Value = "YYYY"
    YearTo,         // Value = "YYYY"
}

record Token(TokenType Type, int Start, int End, string Value = "");

byte[] buffer = new byte[256];

Token ClassifyEmoji(int baseCp, int start, int end)
{
    if (baseCp == 0x1F6AB) return new Token(TokenType.Negate,     start, end);
    if (baseCp == 0x1F5BC) return new Token(TokenType.ArtSearch,  start, end);
    if (baseCp == 0x1F40C) return new Token(TokenType.TypeSlug,   start, end);
    if (baseCp == 0x2764)  return new Token(TokenType.ColorRed,   start, end);
    if (baseCp == 0x1F49A) return new Token(TokenType.ColorGreen, start, end);
    if (baseCp == 0x1F90D) return new Token(TokenType.ColorWhite, start, end);
    if (baseCp == 0x1F5A4) return new Token(TokenType.ColorBlack, start, end);
    if (baseCp == 0x1F499) return new Token(TokenType.ColorBlue,  start, end);
    int errorCode = 0;
    int length = u_charName(baseCp, 0, buffer, buffer.Length, ref errorCode);
    if (errorCode == 0 && length > 0)
    {
        var name = Encoding.ASCII.GetString(buffer, 0, length);
        var matchedType = name.Split(' ').FirstOrDefault(w => creatureTypes.Contains(w));
        if (matchedType != null)
            return new Token(TokenType.CreatureType, start, end, matchedType.ToLower());
        return new Token(TokenType.UnknownEmoji, start, end, name.Split(' ')[0].ToLower());
    }
    return new Token(TokenType.UnknownEmoji, start, end);
}

// 6. Read all stdin, then tokenize into typed tokens
var inputBuilder = new StringBuilder();
string line;
while ((line = Console.ReadLine()) != null)
    inputBuilder.Append(line).Append('\n');
string input = inputBuilder.ToString();

var tokens = new List<Token>();
int textStart = -1;

void FlushTextRange(int end)
{
    if (textStart < 0 || textStart >= end) { textStart = -1; return; }
    var text = input[textStart..end];
    int offset = textStart;
    int last = 0;
    foreach (Match m in yearTokenRe.Matches(text))
    {
        if (m.Index > last)
            tokens.Add(new Token(TokenType.Text, offset + last, offset + m.Index));
        var yr = m.Value;
        if (yr.Length == 5)
            tokens.Add(new Token(TokenType.YearRange, offset + m.Index, offset + m.Index + m.Length,
                ExpandYear(yr[..2]) + " " + ExpandYear(yr[3..])));
        else if (yr[0] == '-')
            tokens.Add(new Token(TokenType.YearTo, offset + m.Index, offset + m.Index + m.Length,
                ExpandYear(yr[1..])));
        else
            tokens.Add(new Token(TokenType.YearFrom, offset + m.Index, offset + m.Index + m.Length,
                ExpandYear(yr[..2])));
        last = m.Index + m.Length;
    }
    if (last < text.Length)
        tokens.Add(new Token(TokenType.Text, offset + last, end));
    textStart = -1;
}

for (int i = 0; i < input.Length; )
{
    int cp = char.ConvertToUtf32(input, i);
    int adv = char.IsSurrogatePair(input, i) ? 2 : 1;

    if (cp == '.')
    {
        FlushTextRange(i);
        tokens.Add(new Token(TokenType.GroupJoin, i, i + adv));
        i += adv;
        continue;
    }

    if (cp == 0x2193) // ↓
    {
        FlushTextRange(i);
        tokens.Add(new Token(TokenType.NorJoin, i, i + adv));
        i += adv;
        continue;
    }

    if (IsEmoji(cp))
    {
        FlushTextRange(i);
        int emojiStart = i;
        i += adv;
        while (i < input.Length)
        {
            int next = char.ConvertToUtf32(input, i);
            int nextAdv = char.IsSurrogatePair(input, i) ? 2 : 1;
            if (next == 0xFE0F || next == 0xFE0E || next == 0x20E3)
            {
                i += nextAdv;
            }
            else if (next == 0x200D && i + nextAdv < input.Length)
            {
                i += nextAdv;
                i += char.IsSurrogatePair(input, i) ? 2 : 1;
            }
            else break;
        }
        tokens.Add(ClassifyEmoji(cp, emojiStart, i));
        continue;
    }

    if (textStart < 0) textStart = i;
    i += adv;
}
FlushTextRange(input.Length);

// 7. Process tokens: push values onto stack, execute command tokens
//    Commands:
//      GroupJoin (.) — join entire stack with spaces, wrap in parens, replace stack with that single value
//      NorJoin (↓)   — join with OR, negate, replace stack
//      Negate (🚫)   — pop top, wrap as "(-top)", push back
//      ArtSearch (🖼️) — pop top, split words, push each as art:"word"
var stack = new Stack<string>();
foreach (var tok in tokens)
{
    switch (tok.Type)
    {
        case TokenType.GroupJoin:
        {
            var joined = "(" + string.Join(" ", stack.Reverse()) + ")";
            stack.Clear();
            stack.Push(joined);
            break;
        }
        case TokenType.NorJoin:
        {
            var joined = "-(" + string.Join(" OR ", stack.Reverse()) + ")";
            stack.Clear();
            stack.Push(joined);
            break;
        }
        case TokenType.Negate:
        {
            if (stack.Count > 0) { var top = stack.Pop(); stack.Push("(-" + top + ")"); }
            break;
        }
        case TokenType.ArtSearch:
        {
            if (stack.Count > 0) {
                var top = stack.Pop();
                foreach (var word in top.Split(" ")) {
                    var bare = word.Contains(':') ? word[(word.LastIndexOf(':') + 1)..] : word;
                    stack.Push("art:\"" + bare + "\"");
                }
            }
            break;
        }
        case TokenType.TypeSlug:    stack.Push("type:slug");   break;
        case TokenType.ColorRed:    stack.Push("color:red");   break;
        case TokenType.ColorGreen:  stack.Push("color:green"); break;
        case TokenType.ColorWhite:  stack.Push("color:white"); break;
        case TokenType.ColorBlack:  stack.Push("color:black"); break;
        case TokenType.ColorBlue:   stack.Push("color:blue");  break;
        case TokenType.CreatureType: stack.Push("type:" + tok.Value); break;
        case TokenType.UnknownEmoji: if (tok.Value.Length > 0) stack.Push(tok.Value); break;
        case TokenType.YearRange:
        {
            var parts = tok.Value.Split(' ');
            stack.Push($"(year>={parts[0]} year<={parts[1]})");
            break;
        }
        case TokenType.YearFrom: stack.Push($"year>={tok.Value}"); break;
        case TokenType.YearTo:   stack.Push($"year<={tok.Value}"); break;
        case TokenType.Text:     stack.Push(input[tok.Start..tok.End]); break;
    }
}

// 8. Write stack contents to stdout (bottom to top)
foreach (var value in stack.Reverse()) {
    Console.Write(value);
    Console.Write(" ");
}

Console.WriteLine("");

// Native function signature delegate
// int32_t u_charName(UChar32 code, UCharNameChoice nameChoice, char *buffer, int32_t bufferLength, UErrorCode *pErrorCode)
delegate int u_charNameDelegate(int codePoint, int nameChoice, byte[] buffer, int bufferLength, ref int pErrorCode);