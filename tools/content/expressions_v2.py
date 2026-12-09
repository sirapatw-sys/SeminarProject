"""Story v2 phase 8: register the emotion faces on the NPC profiles.

Run from the repository root after tools/art/emotion_placeholders.py:
python tools/content/expressions_v2.py
"""
import hashlib
import io
import os
import re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MEANINGS = [
    ("neutral", "สีหน้าปกติ นิ่งๆ"), ("happy", "ดีใจ ยิ้ม พอใจ"), ("sad", "เศร้า เสียใจ น้อยใจ"),
    ("angry", "โกรธ ไม่พอใจ"), ("surprised", "ตกใจ ประหลาดใจ"), ("thinking", "ครุ่นคิด กำลังหาคำตอบ"),
    ("nervous", "กังวล ประหม่า"), ("embarrassed", "เขิน อาย"),
]
STELLE_ALIASES = {"shock": "surprised", "flustered": "embarrassed", "cry": "sad", "blank": "neutral"}


def guid_for(name):
    return hashlib.md5(("emotion-placeholder/" + name).encode("utf-8")).hexdigest()


def entry(npc, emotion, meaning):
    name = "%s_%s.png" % (npc, emotion)
    assert os.path.exists(os.path.join(ROOT, "Assets/Art/Portraits/Emotions", name)), name
    return ('  - emotionId: "%s"\n    meaning: "%s"\n    sprite: {fileID: 21300000, guid: %s, type: 3}\n'
            '    aliases: []\n') % (emotion, meaning, guid_for(name))


def main():
    for npc in ("Alice", "Rina", "Sena"):
        path = os.path.join(ROOT, "Assets/Resources/Knowledge/Npcs/%s.asset" % npc)
        t = io.open(path, encoding="utf-8").read()
        assert t.count("  emotions: []\n") == 1, npc
        t = t.replace("  emotions: []\n", "  emotions:\n" + "".join(entry(npc, e, m) for e, m in MEANINGS))
        io.open(path, "w", encoding="utf-8", newline="").write(t)
        print("edited", npc)

    path = os.path.join(ROOT, "Assets/Resources/Knowledge/Npcs/Stelle.asset")
    t = io.open(path, encoding="utf-8").read()
    for drawn, standard in STELLE_ALIASES.items():
        t, n = re.subn(r'(  - emotionId: "%s"\n    meaning: [^\n]*\n    sprite: [^\n]*\n)' % drawn,
                       lambda m: m.group(1) + '    aliases:\n    - "%s"\n' % standard, t)
        assert n == 1, drawn
    extra = "".join(entry("Stelle", e, m) for e, m in MEANINGS if e not in STELLE_ALIASES.values())
    t = re.sub(r'(?ms)(^  emotions:\n.*?)(?=^  backstory:)', lambda m: m.group(1) + extra, t, count=1)
    io.open(path, "w", encoding="utf-8", newline="").write(t)
    print("edited Stelle")


if __name__ == "__main__":
    main()
