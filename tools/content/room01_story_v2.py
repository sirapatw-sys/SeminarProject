"""Story v2 phase 4: Room01 content (docs/IMPLEMENTATION_PLAN_TH.md 5.2).

Run once from the repository root: python tools/content/room01_story_v2.py
It refuses to run twice (checks for door_chain_plaque in Room01.asset).
New assets reuse the m_Script guids of existing assets of the same type.
"""
import io
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "art"))
import scenelib  # noqa: E402

INTERACTION_SCRIPT = "36255b07bb73faf4fae200dd065a6dad"
PUZZLE_SCRIPT = "52c35ef3a2a10184d898a31d5c374658"
EVENT_SCRIPT = "e5f6a7b8c9d0423ebc4d5e6f7a8b9c0d"
DIALOGUE_SCRIPT = "3b75aa9e7779470c889557275485c8a2"

G = {  # fixed so the script output is reproducible
    "DoorChain_Data": "5701a1c0de0c4a0b9d1e2f3a4b5c6d01",
    "DoorChainLock_Data": "5701a1c0de0c4a0b9d1e2f3a4b5c6d02",
    "TallyMarks_Data": "5701a1c0de0c4a0b9d1e2f3a4b5c6d03",
    "WallClock_Data": "5701a1c0de0c4a0b9d1e2f3a4b5c6d04",
    "SideboardPhoto_Data": "5701a1c0de0c4a0b9d1e2f3a4b5c6d05",
    "FloorPapers_Data": "5701a1c0de0c4a0b9d1e2f3a4b5c6d06",
    "DoorChain_Code": "5701a1c0de0c4a0b9d1e2f3a4b5c6d07",
    "Alice_Brother_Event": "5701a1c0de0c4a0b9d1e2f3a4b5c6d08",
    "Alice_Brother": "5701a1c0de0c4a0b9d1e2f3a4b5c6d09",
}

META = """fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 11400000
  userData:
  assetBundleName:
  assetBundleVariant:
"""

HEAD = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {script}, type: 3}}
  m_Name: {name}
  m_EditorClassIdentifier:
"""


def q(text):
    """A double-quoted YAML scalar."""
    return '"' + text.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n") + '"'


def u(text):
    """Double-quoted with \\uXXXX escapes, for files that already use them."""
    out = []
    for ch in text:
        if ord(ch) > 127:
            out.append("\\u%04X" % ord(ch))
        elif ch == "\n":
            out.append("\\n")
        elif ch in '"\\':
            out.append("\\" + ch)
        else:
            out.append(ch)
    return '"' + "".join(out) + '"'


def rules(items, indent="  ", secondary=False):
    if not items:
        return " []\n"
    s = "\n"
    for t, target, amount in items:
        s += "%s- type: %d\n%s  targetId: %s\n" % (indent, t, indent, target)
        if secondary:
            s += "%s  secondaryId: \n" % indent
        s += "%s  amount: %d\n" % (indent, amount)
    return s


def actions(items, indent="  "):
    if not items:
        return " []\n"
    s = "\n"
    for t, target, amount, text in items:
        s += "%s- type: %d\n%s  targetId: %s\n%s  amount: %d\n%s  text: %s\n" % (
            indent, t, indent, target, indent, amount, indent, q(text) if text else "")
    return s


def write(path, name, script, body):
    full = os.path.join(ROOT, path)
    assert not os.path.exists(full), full
    io.open(full, "w", encoding="utf-8", newline="\n").write(HEAD.format(script=script, name=name) + body)
    io.open(full + ".meta", "w", encoding="utf-8", newline="\n").write(META.format(guid=G[name]))
    print("created", path)


def ref(name):
    return "{fileID: 11400000, guid: %s, type: 2}" % G[name]


def read(path):
    return io.open(os.path.join(ROOT, path), encoding="utf-8").read()


def save(path, text):
    io.open(os.path.join(ROOT, path), "w", encoding="utf-8", newline="").write(text)
    print("edited", path)


def replace_once(text, old, new):
    assert text.count(old) == 1, (old[:60], text.count(old))
    return text.replace(old, new)


SET, HISTORY, GRANT = 0, 5, 12
HAS, MISSING, REL_AT_LEAST = 0, 1, 4


# --------------------------------------------------------------- interactions
def interaction(name, iid, display, message, failure, repeatable, already, conds, acts, puzzle=None):
    body = ""
    if puzzle:
        body += "  inputPuzzle: %s\n" % ref(puzzle)
    body += "  interactionId: %s\n  displayName: %s\n  interactionMessage: %s\n  failureMessage: %s\n" % (
        iid, q(display), q(message), q(failure))
    body += "  repeatable: %d\n  alreadyCompletedMessage: %s\n" % (repeatable, q(already))
    body += "  conditions:" + rules(conds)
    body += "  actions:" + actions(acts)
    write("Assets/Data/Interactions/%s.asset" % name, name, INTERACTION_SCRIPT, body)


PLAQUE = "'[คืน] แล้วตามด้วย [ชั่วโมงที่นาฬิกาหลับ]'"


def create_interactions():
    interaction(
        "DoorChain_Data", "inspect_door_chain", "โซ่คล้องประตู",
        "ขอบประตูด้านมือจับมีโซ่เหล็กคล้องไว้อีกชั้น ปลายโซ่ล็อกด้วยแม่กุญแจรหัสสามหลัก\n"
        "ป้ายทองเหลืองใต้แม่กุญแจสลักไว้ว่า: " + PLAQUE,
        "ตอนนี้ยังดูโซ่ไม่ได้", 0, "ป้ายใต้แม่กุญแจยังเขียนว่า " + PLAQUE, [],
        [(SET, "saw_door_chain", 0, None), (HISTORY, "", 0, "Found a code-locked chain on the Room01 door")])
    interaction(
        "DoorChainLock_Data", "open_door_chain", "แม่กุญแจรหัสบนโซ่",
        "แม่กุญแจดังคลิก โซ่หล่นลงข้างประตู ตอนนี้เหลือแค่รูกุญแจของประตูเท่านั้น",
        "ป้ายใต้แม่กุญแจเขียนว่า " + PLAQUE + "\nฉันยังรู้ไม่พอจะลองหมุนรหัส",
        0, "โซ่ถูกปลดออกแล้ว",
        [(HAS, "counted_tally", 0), (HAS, "inspected_wall_clock", 0)],
        [(SET, "door_chain_open", 0, None), (HISTORY, "", 0, "Opened the door chain with code 703")],
        puzzle="DoorChain_Code")
    interaction(
        "TallyMarks_Data", "inspect_tally_marks", "รอยขีดข้างประตู",
        "รอยขีดบนวอลเปเปอร์ข้างประตูกรีดเป็นกลุ่มละห้าเส้นหนึ่งกลุ่ม แล้วตามด้วยอีกสองเส้น รวมเจ็ดเส้น\n"
        "เหมือนมีใครนับคืนไว้ทีละคืน... เส้นสุดท้ายยังดูใหม่อยู่เลย",
        "มีรอยขีดเล็กๆ บนวอลเปเปอร์ข้างประตู ตอนนี้ยังไม่รู้ว่ามันนับอะไรอยู่",
        1, "", [(HAS, "saw_door_chain", 0)], [(SET, "counted_tally", 0, None)])
    interaction(
        "WallClock_Data", "inspect_wall_clock", "นาฬิกาแขวน",
        "นาฬิกาแขวนหยุดเดิน เข็มสั้นชี้เลขสาม เข็มยาวชี้เลขสิบสอง ตีสามพอดี\n"
        "เข็มวินาทีสั่นอยู่กับที่ เหมือนพยายามจะเดินต่อแต่ไปไม่ได้",
        "ตอนนี้ยังดูนาฬิกาไม่ได้", 1, "", [], [(SET, "inspected_wall_clock", 0, None)])
    interaction(
        "SideboardPhoto_Data", "inspect_sideboard_photo", "รูปถ่ายบนตู้",
        "บนตู้ริมผนังมีรูปถ่ายใส่กรอบ ชายคนหนึ่งถือนาฬิกาพกยืนข้างเด็กหญิงผมเปีย\n"
        "ด้านหลังรูปเขียนไว้ว่า: 'พ่อจะกลับก่อนตีสาม — อ.'",
        "ตอนนี้ยังดูรูปไม่ได้", 1, "", [], [(SET, "inspected_family_photo", 0, None)])
    interaction(
        "FloorPapers_Data", "inspect_floor_papers", "กระดาษบนพื้น",
        "กระดาษที่กระจายบนพื้นส่วนใหญ่เป็นใบเสร็จร้านซ่อมนาฬิกา\nแผ่นที่ยังอ่านออกลงวันที่ 3 กรกฎาคม 1951",
        "ตอนนี้ยังดูกระดาษไม่ได้", 1, "", [], [(SET, "inspected_floor_papers", 0, None)])

    body = "  puzzleId: door_chain_code\n  title: %s\n  question: %s\n  translation: \n  numeric: 1\n" % (
        q("แม่กุญแจรหัสบนโซ่ประตู"), q("ใส่รหัส 3 หลัก: [คืน] แล้วตามด้วย [ชั่วโมงที่นาฬิกาหลับ]"))
    body += "  acceptedAnswers:\n  - 703\n"
    body += "  conditions:" + rules([(HAS, "counted_tally", 0), (HAS, "inspected_wall_clock", 0)], secondary=True)
    body += "  successActions: []\n  solvedFlag: door_chain_open\n  failureMessage: %s\n" % q("แม่กุญแจไม่ขยับ รหัสยังไม่ถูก")
    write("Assets/Data/Puzzles/DoorChain_Code.asset", "DoorChain_Code", PUZZLE_SCRIPT, body)


def edit_existing_interactions():
    path = "Assets/Data/Interactions/Door_Data.asset"
    t = read(path)
    t = replace_once(t, "  conditions:\n  - type: 2\n    targetId: key\n    amount: 0\n",
                     "  conditions:\n  - type: 2\n    targetId: key\n    amount: 0\n"
                     "  - type: 0\n    targetId: door_chain_open\n    amount: 0\n")
    t = replace_once(t, "    targetId: escape_room_complete\n    amount: 0\n    text: \n",
                     "    targetId: escape_room_complete\n    amount: 0\n    text: \n"
                     "  - type: %d\n    targetId: room01_complete" % GRANT + "\n    amount: 2\n    text: \n")
    t = re.sub(r"(?m)^  failureMessage: .*$",
               lambda m: "  failureMessage: " + u("ประตูล็อกอยู่ ต้องมีกุญแจ และยังมีโซ่คล้องอีกชั้นที่ต้องปลดก่อน"), t, count=1)
    save(path, t)

    path = "Assets/Data/Interactions/Painting_Data.asset"
    t = read(path)
    t = replace_once(t, "ฉันซ่อนไว้ตรงนั้น'\"\n  failureMessage",
                     "ฉันซ่อนไว้ตรงนั้น'\\nลายมือนี้ดูคุ้นตาอย่างประหลาด\"\n  failureMessage")
    save(path, t)


# --------------------------------------------------------------- room knowledge
def fact(fid, statement, flag, title=None, aliases=None, carry=False, answer=False, protected=None):
    s = "  - factId: %s\n" % fid
    if title:
        s += "    canShareAsEvidence: 1\n    evidenceTitle: %s\n" % q(title)
    if aliases:
        s += "    evidenceAliases: [%s]\n" % ", ".join(q(a) for a in aliases)
    s += "    statement: %s\n" % q(statement)
    s += "    revealedWhen:\n    - type: 0\n      targetId: %s\n      amount: 0\n" % flag
    s += "    isPuzzleAnswer: %d\n" % (1 if answer else 0)
    if protected:
        s += "    protectedTerms:\n" + "".join("    - %s\n" % q(p) for p in protected)
    if carry:
        s += "    carryAcrossRooms: 1\n"
    return s


def step_extra(nudge, solution, branch, topics, evidence=()):
    s = "    nudgeHint: %s\n    solutionHint: %s\n    branchId: %s\n" % (q(nudge), q(solution), branch)
    s += "    topicTerms: [%s]\n" % ", ".join(q(t) for t in topics)
    s += "    requiredEvidence: [%s]\n" % ", ".join(evidence)
    return s


def step(sid, summary, iid, available, completed, hints, branch, topics, evidence=()):
    s = "  - stepId: %s\n    summary: %s\n    interactionId: %s\n" % (sid, q(summary), iid)
    s += "    availableWhen:" + rules([(HAS, f, 0) for f in available], "    ")
    s += "    completedWhen:" + rules([(HAS, f, 0) for f in completed], "    ")
    s += "    vagueHint: %s\n    normalHint: %s\n    explicitHint: %s\n" % (q(hints[1]), q(hints[2]), q(hints[3]))
    s += step_extra(hints[0], hints[4], branch, topics, evidence)
    return s


def edit_room():
    path = "Assets/Resources/Knowledge/Rooms/Room01.asset"
    t = read(path)
    assert "door_chain_plaque" not in t, "already applied"
    t = replace_once(t, '  - "note margin"\n',
                     '  - "note margin"\n' + "".join("  - %s\n" % q(w) for w in (
                         "โซ่", "รอยขีด", "นาฬิกาแขวน", "รูปถ่าย", "กระดาษบนพื้น", "chain", "tally", "clock", "photo")))
    t = replace_once(t, "ประตูทางออกอยู่มุมขวาบน ข้างประตู",
                     "ประตูทางออกอยู่มุมขวาบน มีโซ่คล้องแม่กุญแจรหัสอีกชั้น ข้างประตู")
    t = replace_once(t, "      targetId: inspected_painting\n      amount: 0\n    isPuzzleAnswer: 0\n  - factId: desk_note",
                     "      targetId: inspected_painting\n      amount: 0\n    isPuzzleAnswer: 0\n"
                     "    carryAcrossRooms: 1\n  - factId: desk_note")
    new_facts = (
        fact("door_chain_plaque", "ประตูทางออกมีโซ่คล้องอีกชั้น ล็อกด้วยแม่กุญแจรหัสสามหลัก ป้ายใต้แม่กุญแจเขียนว่า " + PLAQUE,
             "saw_door_chain", "ป้ายบนโซ่คล้องประตู", ["ป้าย", "โซ่", "ป้ายบนโซ่"]) +
        fact("door_tally", "ข้างประตูมีรอยขีดนับบนวอลเปเปอร์ เป็นกลุ่มห้าเส้นหนึ่งกลุ่มกับอีกสองเส้น รวมเจ็ดเส้น เหมือนมีคนนับคืน",
             "counted_tally", "รอยขีดข้างประตู", ["รอยขีด", "รอยนับ"], carry=True) +
        fact("wall_clock_three", "นาฬิกาแขวนในห้องทำงานหยุดที่ตีสามพอดี (03:00) เข็มวินาทีสั่นอยู่กับที่",
             "inspected_wall_clock", "นาฬิกาแขวนที่หยุดเดิน", ["นาฬิกาแขวน", "นาฬิกา"], carry=True) +
        fact("family_photo", "รูปถ่ายบนตู้ริมผนัง ชายถือนาฬิกาพกยืนกับเด็กหญิงผมเปีย หลังรูปเขียนว่า 'พ่อจะกลับก่อนตีสาม — อ.'",
             "inspected_family_photo", "รูปถ่ายบนตู้ริมผนัง", ["รูปถ่าย", "รูปครอบครัว"], carry=True) +
        fact("floor_papers_1951", "ใบเสร็จร้านซ่อมนาฬิกาที่กระจายบนพื้น ลงวันที่ 3 กรกฎาคม 1951",
             "inspected_floor_papers", "ใบเสร็จบนพื้น", ["ใบเสร็จ", "กระดาษบนพื้น"], carry=True) +
        fact("door_chain_code", "รหัสแม่กุญแจบนโซ่ประตูคือ 703: จำนวนคืนจากรอยขีด (7) ต่อด้วยชั่วโมงที่นาฬิกาหยุดแบบสองหลัก (03)",
             "saw_door_chain", answer=True, protected=["703"]))
    t = replace_once(t, "  steps:\n", new_facts + "  steps:\n")

    # line A: add the two new tiers and the selector data
    extras = {
        "explicitHint: \"ภาพวาดบนผนังนั่นดูแปลกๆ นะ ลองไปดูใกล้ๆ สิ\"\n": step_extra(
            "ห้องนี้เงียบจนน่าอึดอัด ลองเดินดูรอบๆ ก่อนก็ได้", "ยกกรอบภาพวาดบนผนังขึ้นดู ด้านหลังมีข้อความเขียนไว้",
            "A", ["ภาพวาด", "กรอบภาพ", "painting"]),
        "explicitHint: \"ลองไปดูแถวโต๊ะทำงานสิ\"\n": step_extra(
            "ข้อความที่เจอน่าจะเขียนถึงที่ไหนสักแห่งในห้องนี้", "ตรวจขอบโต๊ะทำงาน มีกระดาษโน้ตซ่อนอยู่",
            "A", ["โต๊ะ", "ขอบโต๊ะ", "desk"], ["painting_arrow"]),
        "เธอเป็นคนเลือกลำดับและลองเองนะ\"\n": step_extra(
            "ตัวเลขบนกระดาษอาจยังไม่ได้บอกทุกอย่าง", "อ่านตัวเลขบนโน้ตจากขวาไปซ้าย ได้ 4592",
            "A", ["ลิ้นชัก", "แม่กุญแจ", "drawer"], ["desk_note", "note_direction"]),
        "explicitHint: \"ลองเอากุญแจที่ได้มาไปที่ประตูดูสิ\"\n": step_extra(
            "เหมือนทางออกจะอยู่ไม่ไกลแล้วนะ", "เอากุญแจทองเหลืองไปไขประตูทางออก",
            "exit", ["ประตู", "กุญแจ", "door"], ["drawer_key"]),
    }
    for anchor, extra in extras.items():
        t = replace_once(t, anchor, anchor + extra)

    t = replace_once(t, "    availableWhen:\n    - type: 2\n      targetId: key\n      amount: 0\n    completedWhen:\n"
                        "    - type: 0\n      targetId: door_unlocked\n",
                     "    availableWhen:\n    - type: 2\n      targetId: key\n      amount: 0\n"
                     "    - type: 0\n      targetId: door_chain_open\n      amount: 0\n    completedWhen:\n"
                     "    - type: 0\n      targetId: door_unlocked\n")

    line_b = (
        step("inspect_door_chain", "ตรวจโซ่คล้องประตูและป้ายใต้แม่กุญแจ", "inspect_door_chain", [], ["saw_door_chain"], [
            "ประตูนี่ดูแน่นหนากว่าที่คิดนะ", "ลองดูที่ประตูอีกทีสิ ไม่ได้มีแค่รูกุญแจหรอก",
            "ลองดูที่ประตูอีกทีสิ ไม่ได้มีแค่รูกุญแจหรอก", "ป้ายบนโซ่บอกว่ารหัสมาจากสองอย่างในห้องนี้",
            "โซ่ต้องใช้จำนวนคืนกับชั่วโมงที่นาฬิกาหยุด"], "B", ["โซ่", "ป้าย", "chain"]) +
        step("count_tally", "นับรอยขีดข้างประตู", "inspect_tally_marks", ["saw_door_chain"], ["counted_tally"], [
            "ห้องนี้มีร่องรอยของคนที่อยู่มานาน", "ผนังข้างประตูมีรอยอะไรบางอย่าง",
            "ป้ายพูดถึง 'คืน' ...รอยข้างประตูน่าจะนับอะไรอยู่", "รอยขีดแต่ละเส้นคือหนึ่งคืน ลองนับดู",
            "รอยขีดมีทั้งหมด 7 เส้น"], "B", ["รอยขีด", "รอยนับ", "tally"], ["door_chain_plaque"]) +
        step("read_wall_clock", "ดูว่านาฬิกาแขวนหยุดที่เวลาไหน", "inspect_wall_clock", [], ["inspected_wall_clock"], [
            "ห้องนี้เงียบผิดปกติ ไม่มีเสียงอะไรเดินเลย", "นาฬิกาบนผนังหยุดเดินนะ",
            "ป้ายพูดถึง 'ชั่วโมงที่นาฬิกาหลับ' นาฬิกาที่หยุดอยู่ช่วยได้", "ดูว่าเข็มชั่วโมงหยุดที่เลขอะไร",
            "นาฬิกาหยุดที่ตีสามพอดี"], "B", ["นาฬิกาแขวน", "นาฬิกา", "clock"]) +
        step("open_door_chain", "ใส่รหัสจากรอยขีดและนาฬิกาเพื่อปลดโซ่", "open_door_chain",
             ["counted_tally", "inspected_wall_clock"], ["door_chain_open"], [
                 "เรามีข้อมูลพอแล้วมั้ง", "กลับไปที่โซ่ประตูสิ",
                 "เอาจำนวนคืนที่นับได้ มาต่อกับชั่วโมงของนาฬิกาที่หยุด", "เรียงเป็น [คืน][ชั่วโมงสองหลัก]",
                 "รหัสคือ 703"], "B", ["โซ่", "รหัสโซ่", "แม่กุญแจบนโซ่", "chain"],
             ["door_tally", "wall_clock_three"]))
    t = replace_once(t, "  - stepId: unlock_door\n", line_b + "  - stepId: unlock_door\n")
    save(path, t)


# --------------------------------------------------------------- Alice
def edit_alice():
    path = "Assets/Resources/Knowledge/Npcs/Alice.asset"
    t = read(path)
    t = replace_once(t, '"จำไม่ได้ว่ามาอยู่ในตึกนี้ได้อย่างไร ความจำสุดท้ายคือกำลังเดินกลับบ้านตอนหัวค่ำ"',
                     '"จำไม่ได้ว่ามาอยู่ในตึกนี้ได้อย่างไร ความจำสุดท้ายคือกำลังเดินกลับบ้านตอนฝนเริ่มตกหนัก มีคนที่บ้านโทรมาถามว่าจะถึงกี่โมง"')
    t = replace_once(t, '    - "เดินกลับบ้านตอนหัวค่ำ"\n', '    - "เดินกลับบ้านตอนฝนเริ่มตกหนัก"\n')
    t = replace_once(t, '    when:\n    - type: 4\n      targetId: "Alice"\n      secondaryId: ""\n      amount: 70\n'
                        '    statement: "มีน้องชาย',
                     '    when:\n    - type: 0\n      targetId: "alice_brother_unlocked"\n      secondaryId: ""\n      amount: 0\n'
                     '    statement: "มีน้องชาย')
    learned = ""
    for fid in ("door_chain_plaque", "door_tally", "wall_clock_three", "family_photo", "floor_papers_1951"):
        learned += ('  - factId: "%s"\n    when:\n    - type: 0\n      targetId: "evidence.Alice.Room01.%s.shared"\n'
                    '      secondaryId: ""\n      amount: 0\n') % (fid, fid)
    learned += ('  - factId: "door_chain_code"\n    when:\n    - type: 0\n      targetId: "saw_door_chain"\n'
                '      secondaryId: ""\n      amount: 0\n')
    t = replace_once(t, "  forbiddenFactIds: []\n", learned + "  forbiddenFactIds: []\n")

    def reaction(fid, when, reply, repeat, delta, acts=()):
        s = "  - factId: %s\n    when:%s    reply: %s\n    repeatReply: %s\n    relationshipDelta: %d\n" % (
            fid, rules(when, "    "), q(reply), q(repeat), delta)
        if acts:
            s += "    actions:" + actions(acts, "    ")
        return s

    reactions = (
        reaction("family_photo", [(REL_AT_LEAST, "Alice", 40)],
                 "...เด็กในรูปรอพ่ออยู่สินะ ที่บ้านฉันก็มีคนตัวเล็กๆ รอฉันอยู่เหมือนกัน ...ช่างเถอะ ไม่ได้สำคัญอะไรหรอก",
                 "รูปนี้ฉันดูแล้ว ...ถ้าอยากรู้เรื่องที่บ้านฉัน ถามตรงๆ ก็ได้", 2,
                 [(SET, "alice_brother_unlocked", 0, None),
                  (7, "Alice", 0, "Alice เผลอเล่าว่ามีคนตัวเล็กๆ รออยู่ที่บ้าน หลังเห็นรูปเด็กหญิงที่รอพ่อ")]) +
        reaction("family_photo", [], "...รูปเก่ามาก เด็กคนนี้ดูเหมือนกำลังรอใครสักคน",
                 "ฉันดูรูปนี้แล้ว", 1) +
        reaction("door_tally", [], "...เจ็ดเส้น ถ้าเป็นการนับคืน ก็แปลว่ามีคนอยู่ที่นี่มาเจ็ดคืนแล้ว ...ฉันไม่ชอบความคิดนี้เลย",
                 "รอยขีดเจ็ดเส้นนั่นฉันจำได้", 1) +
        reaction("wall_clock_three", [], "นาฬิกาหยุดตอนตีสาม ...ในห้องนี้ไม่มีอะไรเดินเลยสักอย่าง",
                 "ฉันรู้แล้วว่านาฬิกาหยุดที่ตีสาม", 1))
    t = replace_once(t, "  givesHints: 1\n", reactions + "  givesHints: 1\n")
    save(path, t)


def create_event():
    body = "  dialogueId: alice_brother\n  speakerId: Alice\n  speakerName: Alice\n  lines:\n"
    body += "  - %s\n  - %s\n" % (q("...นี่ เธอเคยมีใครสักคนรอเธออยู่ที่บ้านไหม"),
                                    q("ฉันมีน้องชายตัวเล็กๆ อยู่บ้านคนเดียว ...ถ้าฉันไม่กลับไป เขาจะต้องนั่งรอแบบนั้นทั้งคืน"))
    body += "  choices:\n"
    for option, response, delta in (
            ("เราจะออกไปด้วยกัน เธอได้กลับไปหาน้องแน่", "...อืม ขอบใจ ฉันไม่ได้ขอให้สัญญานะ แต่ฉันจะจำไว้", 2),
            ("เล่าเรื่องน้องให้ฟังอีกหน่อยสิ", "...เขาชอบโทรมาถามว่าพี่จะถึงกี่โมง ช่างเถอะ ไปหาทางออกกันต่อ", 1)):
        body += "  - optionText: %s\n    responseText: %s\n    actions:" % (q(option), q(response))
        body += actions([(SET, "alice_brother_unlocked", 0, None), (4, "Alice", delta, None),
                         (7, "Alice", 0, "Alice เล่าให้ผู้เล่นฟังว่ามีน้องชายรออยู่ที่บ้านคนเดียว")], "    ")
    write("Assets/Data/Dialogue/Alice_Brother.asset", "Alice_Brother", DIALOGUE_SCRIPT, body)

    body = """  eventId: alice_brother
  npcId: Alice
  triggerType: 2
  metricId:
  relatedNpcId:
  threshold: 0
  minimumRoomTimeSeconds: 60
  weight: 1
  cooldownSeconds: 120
  expiresSeconds: 120
  repeatable: 0
  useAiDialogue: 0
  completeOnChoice: 1
  storyBeat: 1
  autoStart: 0
  freeTopic: 0
  situationPrompt: %s
  tonePrompt: %s
  dialogue: %s
  offlineVariants: []
  conditions:
  - type: 4
    targetId: Alice
    amount: 60
  - type: 1
    targetId: alice_brother_unlocked
    amount: 0
""" % (q("Alice สนิทกับผู้เล่นพอจะเล่าเรื่องน้องชายที่รออยู่ที่บ้าน"), q("ปากแข็ง เสียงเบา จริงใจ"), ref("Alice_Brother"))
    write("Assets/Data/Events/Alice_Brother_Event.asset", "Alice_Brother_Event", EVENT_SCRIPT, body)

    homesick = "  - {fileID: 11400000, guid: f2a3b4c5d6e74015c3be2f3a4b5c6d7e, type: 2}\n"
    for scene in ("Room01", "Room02", "Room03"):
        path = "Assets/Scenes/%s.unity" % scene
        t = read(path)
        nl = "\r\n" if "\r\n" in t else "\n"
        old = homesick.replace("\n", nl)
        t = replace_once(t, old, old + ("  - %s\n" % ref("Alice_Brother_Event")).replace("\n", nl))
        save(path, t)


def edit_companion():
    path = "Assets/Data/Companions/Room01_Companion.asset"
    t = read(path)
    t = replace_once(t, '    inspectLine: "ฉันตรวจประตูแล้ว ถ้าจะออกจากห้องให้เธอเป็นคนเปิดเอง ฉันจะไปด้วย"\n',
                     '    inspectLine: "ฉันดูประตูแล้ว นอกจากรูกุญแจยังมีโซ่คล้องอีกชั้น ข้างประตูก็มีรอยขีดบนวอลเปเปอร์ ลองไปดูใกล้ๆ เองนะ"\n')
    spot = """  - id: door_tally_marks
    point: {x: 4.4, y: 1.1}
    inspectSeconds: 2
    factId:
    inspectingLine: "รอยขีดบนวอลเปเปอร์ข้างประตูนี่... เหมือนมีใครนับอะไรไว้ เธอลองนับเองดูสิ"
    conditions:
    - type: 0
      targetId: saw_door_chain
      amount: 0
    - type: 1
      targetId: counted_tally
      amount: 0
"""
    t = replace_once(t, "  - id: open_floor\n", spot + "  - id: open_floor\n")
    save(path, t)


# --------------------------------------------------------------- scene
def edit_scene():
    s = scenelib.Scene(os.path.join(ROOT, "Assets/Scenes/Room01.unity"))
    painting = s.gameobject_by_name("Painting")
    parent = int(re.search(r"m_Father: \{fileID: (\d+)\}", s.get(s.transform_of(painting))).group(1))

    def add(name, x, y, w, h, data, follow=None):
        go, _ = s.new_gameobject(name, parent, x, y)
        s.add_box(go, w, h, trigger=True)
        fields = "  interactionData: %s\n" % ref(data)
        fields += "  followUpInteraction: %s\n  followUpWhenFlag: \n" % (ref(follow) if follow else "{fileID: 0}")
        s.add_script(go, "ObjectInteraction", fields)

    # pixel boxes from tools/art/Room01_Study_Dark_layout.json; y like the other wall props
    add("DoorChain", 6.35, 1.528, 0.8, 1.574, "DoorChain_Data", "DoorChainLock_Data")
    add("TallyMarks", 4.4, 1.528, 0.7, 1.574, "TallyMarks_Data")
    add("WallClock", -1.759, 1.528, 1.0, 1.574, "WallClock_Data")
    add("SideboardPhoto", 3.148, 1.528, 1.8, 1.574, "SideboardPhoto_Data")
    add("FloorPapers", -2.4, -1.9, 1.6, 1.0, "FloorPapers_Data")
    s.save()


if __name__ == "__main__":
    create_interactions()
    edit_existing_interactions()
    edit_room()
    edit_alice()
    create_event()
    edit_companion()
    edit_scene()
