#!/usr/bin/env python3
"""Fetches the verses, hadiths and adhkar the app shows, and writes Sources/GeziraCore/ReadingsData.swift.

Only the choice is made here. Every text comes from QuranEnc.com and HadeethEnc.com unchanged; a dhikr is
an exact quotation from its hadith, the hadith's explanation or a verse, and the script stops if it is not found there.
HadeethEnc shows no version number for its Arabic edition, so the date of fetching stands in for it. Run it again to take the sources' newer versions.
"""
import datetime, json, re, sys, urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

TAFSIR = "arabic_moyassar"
VERSES = """2:152 2:153 3:200 7:199 7:204 9:119 11:115 13:28 14:7 15:98 16:128 21:107 25:74 29:69 30:60 33:41 33:56 33:70 35:34 40:60 42:19 47:7
50:16 50:18 51:55 51:56 51:58 53:39 55:60 67:2 73:8 87:14 90:4 91:9 93:5 93:11 94:5 94:6 99:7 108:1 110:3 112:1 2:45 3:92 3:139 6:162 8:33 10:62 17:80 17:82 20:14 23:1 24:56""".split()
HADITHS = """5382 3636 4177 65928 3762 3475 3581 3702 3716 4319 4560 4939 5332 5348 5351 5354 5367 5372 5437 5439 5478 5518 5796 5803 5811
5866 3574 3777 4704 4717 5333 6209 6454 65087 65716 66132 2967 3219 3563 3584 4928 6103 10851 2979 3493 5449 5814 5913 5507
3567 66245 66234 5545 3596 3232 5495 66225 4314 5800 58120""".split()

# The hadith of the day in Ramadan: days 1 to 19, then the last ten nights, which start on the evening of the 20th.
RAMADAN = "65491 4498 4196 3546 4438 66270 6271 4525 3738 6185 65512 6179 6105 4457 65240 65498 65513 65525 65497".split()
LAST_TEN = "4202 4540 4944 3755 4545 65514 4459".split()

# (source, first words, last words, times). The quotation runs from the first words to the last, letters compared without marks.
THREE = [("112", None, None, 3), ("113", None, None, 3), ("114", None, None, 3)]
BOTH = [("6093", "بسم الله الذي لا يضر", "وهو السميع العليم", 3),
        ("5503", "اللهم أنت ربي", "فإنه لا يغفر الذنوب إلا أنت", 1),
        ("3006", "اللهم فاطر", "إلى مسلم", 1),
        ("5485", "اللهم إني أسألك العافية", "من تحتي", 1)]
SETS = {
    "morning": [("5490", "اللهم بك أصبحنا", "وإليك النشور", 1)] + BOTH + [("5508", "سبحان الله وبحمده", "ومداد كلماته", 3)] + [(a, b, c, d, "6082") for a, b, c, d in THREE],
    "evening": [("5490", "اللهم بك أمسينا، وبك أصبحنا", "وإليك المصير", 1)] + BOTH + [("66086", "أعوذ بكلمات الله", "ما خلق", 3)] + [(a, b, c, d, "6082") for a, b, c, d in THREE],
    "prayer": [("10947", "أستغفر الله", "أستغفر الله", 3), ("10947", "اللهم أنت السلام", "والإكرام", 1),
               ("65102", "لا إله إلا الله وحده", "منك الجد", 1), ("6203", "لا إله إلا الله وحده", "كره الكافرون", 1),
               ("3518", "اللهم أعني", "عبادتك", 1),
               ("6211", "سبحان الله", "سبحان الله", 33, "10948"), ("6211", "الحمد لله", "الحمد لله", 33, "10948"), ("6211", "الله أكبر", "الله أكبر", 33, "10948"),
               ("10948", "لا إله إلا الله وحده", "شيء قدير", 1),
               ("2:255", None, None, 1, "10950")] + [(a, b, c, 1, "65103") for a, b, c, d in THREE],
}
IFTAR = ("65511", "ذهب الظمأ", "إن شاء الله", 1)
SURAHS = {112: 4, 113: 5, 114: 6}


def get(url):
    for attempt in range(4):
        try:
            return json.load(urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "Gezira"}), timeout=30))
        except Exception as e:
            error = e
    sys.exit(f"{url}: {error}")


def page(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"}), timeout=30).read().decode()


def verse(ref):
    s, a = ref.split(":")
    r = get(f"https://quranenc.com/api/v1/translation/aya/{TAFSIR}/{s}/{a}")["result"]
    assert (r["sura"], r["aya"]) == (s, a)
    return {"sura": int(s), "aya": int(a), "text": r["arabic_text"].strip(), "meaning": r["translation"].strip()}


def hadith(i):
    h = get(f"https://hadeethenc.com/api/v1/hadeeths/one/?language=ar&id={i}")
    assert h["id"] == i
    return {"id": int(i), "title": h["title"].strip(), "text": h["hadeeth"].strip(), "from": h["attribution"].split("\n")[0].strip(),
            "grade": h["grade"].strip(), "explanation": h["explanation"].strip()}


def letters(s):
    """Letters only, with the place of each in the original."""
    out, places = [], []
    for i, c in enumerate(s):
        if "\u0621" <= c <= "\u064a" and c != "\u0640" or c == "\u0671":
            out.append({"أ": "ا", "إ": "ا", "آ": "ا", "\u0671": "ا"}.get(c, c)); places.append(i)
    return "".join(out), places


def quote(text, first, last):
    flat, places = letters(text)
    a, b = letters(first)[0], letters(last)[0]
    start = flat.find(a)
    end = flat.find(b, start)
    if start < 0 or end < 0:
        sys.exit(f"not in the source: {first} … {last}")
    stop = places[end + len(b) - 1] + 1
    while stop < len(text) and "\u064b" <= text[stop] <= "\u0652":
        stop += 1
    return text[places[start]:stop]


def main():
    with ThreadPoolExecutor(6) as pool:
        verses = list(pool.map(verse, VERSES))
        needed = dict.fromkeys(HADITHS + RAMADAN + LAST_TEN + [IFTAR[0]] + [str(x) for s in SETS.values() for i in s for x in (i[0], i[-1]) if str(x).isdigit() and int(x) > 200])
        hadiths = dict(zip(needed, pool.map(hadith, needed)))
        extra = {r: v for r, v in zip(["2:255"], [verse("2:255")])}
        surahs = {n: list(pool.map(verse, [f"{n}:{a}" for a in range(1, k + 1)])) for n, k in SURAHS.items()}

    def dhikr(item):
        src, first, last, times = item[:4]
        proof = item[4] if len(item) > 4 else src
        if src in extra:
            text = extra[src]["text"]
        elif int(src) in SURAHS:
            text = " ۝ ".join(v["text"] for v in surahs[int(src)])
        else:
            # The evening's words start without اللهم in this hadith; its explanation gives them in full.
            h = hadiths[src]
            text = quote(h["explanation" if letters(first)[0] not in letters(h["text"])[0] else "text"], first, last)
        return {"text": text, "times": times, "hadith": int(proof), "isQuran": src in extra or src.isdigit() and int(src) in SURAHS}

    for v in verses:
        assert len(letters(v["text"])[0]) <= 66, v
    version = re.search(r"[Vv](\d+\.\d+\.\d+)", re.sub(r"<[^>]+>", " ", page(f"https://quranenc.com/ar/browse/{TAFSIR}"))).group(1)
    data = {"tafsirVersion": version, "fetched": datetime.date.today().isoformat(),
            "verses": verses, "hadiths": list(hadiths.values()), "daily": [int(h) for h in HADITHS],
            "ramadan": [int(h) for h in RAMADAN], "lastTen": [int(h) for h in LAST_TEN], "iftar": dhikr(IFTAR),
            "sets": {k: [dhikr(i) for i in v] for k, v in SETS.items()}}
    body = json.dumps(data, ensure_ascii=False, indent=0)
    assert '"###' not in body
    out = Path(__file__).parent.parent / "Sources/GeziraCore/ReadingsData.swift"
    out.write_text('// Written by tools/fetch-readings.py. Do not edit: the texts must stay as QuranEnc.com and HadeethEnc.com publish them.\n'
                   'let readingsJSON = ###"""\n' + body + '\n"""###\n')
    print(version, len(verses), len(hadiths), len(body))
    for v in verses:
        print(v["sura"], v["aya"], len(letters(v["text"])[0]), v["text"])
    for h in HADITHS + RAMADAN + LAST_TEN:
        print(h, hadiths[h]["grade"], "|", hadiths[h]["title"])
    for k, s in data["sets"].items():
        for d in s:
            print(k, d["times"], d["text"])


main()
