#!/usr/bin/env bash
set -euo pipefail

SCRIPT="$(dirname "$0")/compile-scrygolf.csx"
RUNNER="$HOME/.dotnet/tools/dotnet-script"
PASS=0
FAIL=0

run() {
    printf '%s' "$1" | "$RUNNER" "$SCRIPT" 2>/dev/null | tr -s ' ' | sed 's/ $//'
}

check() {
    local desc="$1" input="$2" expected="$3"
    local actual
    actual=$(run "$input")
    if [[ "$actual" == "$expected" ]]; then
        echo "PASS: $desc"
        (( PASS++ )) || true
    else
        echo "FAIL: $desc"
        echo "      input:    $input"
        echo "      expected: $expected"
        echo "      actual:   $actual"
        (( FAIL++ )) || true
    fi
}

# Plain text passthrough
check "plain text"            "lightning bolt"         "lightning bolt"

# Creature type emojis
check "wolf emoji"            $'🐺'                    "type:wolf"
check "dragon emoji"          $'🐉'                    "type:dragon"
check "goblin emoji"          $'👺'                    "type:goblin"
check "snail → slug"          $'🐌'                    "type:slug"

# Color emojis
check "red heart"             $'❤️'                    "color:red"
check "green heart"           $'💚'                    "color:green"
check "white heart"           $'🤍'                    "color:white"
check "black heart"           $'🖤'                    "color:black"
check "blue heart"            $'💙'                    "color:blue"

# Year predicates
check "year range"            "97-06"                  "(year>=1997 year<=2006)"
check "year from"             "01-"                    "year>=2001"
check "year to"               "-99"                    "year<=1999"
check "year century cutoff"   "30-"                    "year>=1930"
check "year embedded in text" "goblin 97-06 instant"   "goblin (year>=1997 year<=2006) instant"

# Group join (.)
check "group join"            $'🐺🐉.'                 "(type:wolf type:dragon)"

# NOR join (↓)
check "nor join"              $'🐺🐉↓'                 "-(type:wolf OR type:dragon)"

# Negate (🚫)
check "negate"                $'🐺🚫'                  "(-type:wolf)"

# Art search (🖼️)
check "art search plain text"   $'lightning🖼️'   'art:"lightning"'
check "art search type: unwrap" $'🐺🖼️'          'art:"wolf"'

# Combination
check "wolf or dragon, negated" $'🐺🐉↓'               "-(type:wolf OR type:dragon)"
check "type + color + year"     $'🐺❤️97-06.'           "(type:wolf color:red (year>=1997 year<=2006))"

echo ""
echo "Results: $PASS passed, $FAIL failed"
[[ $FAIL -eq 0 ]]
