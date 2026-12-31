"""Story v2 phase 5: Room02 content (docs/IMPLEMENTATION_PLAN_TH.md 5.3).

Run once from the repository root: python tools/content/room02_story_v2.py
Reuses the helpers of room01_story_v2.py.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import room01_story_v2 as lib  # noqa: E402
from room01_story_v2 import (q, rules, actions, read, save, replace_once, fact, step,  # noqa: E402
                             SET, HISTORY, HAS)

CASE_FACT = 14  # ConditionType.CaseFactRevealed
lib.G.update({
    "ClockworkSet_Data": "5702a1c0de0c4a0b9d1e2f3a4b5c6d01",
    "Clockwork_Code": "5702a1c0de0c4a0b9d1e2f3a4b5c6d02",
})


def create():
    gates = [(HAS, "inspected_clockwork", 0), (CASE_FACT, "wall_clock_three", 0)]
    body = "  inputPuzzle: %s\n" % lib.ref("Clockwork_Code")
    body += "  interactionId: set_clockwork\n  displayName: %s\n  interactionMessage: %s\n  failureMessage: %s\n" % (
        q("ช่องตั้งเวลาบนแผงเฟือง"),
        q("ช่องตั้งเวลาลงล็อกพร้อมกันทั้งสี่ช่อง เฟืองทุกตัวสะดุ้งแล้วเริ่มหมุน\n"
          "เสียงติ๊กดังขึ้นครั้งเดียวทั่วหอสมุด เหมือนเวลาได้ก้าวไปข้างหน้าหนึ่งก้าว"),
        q("ใต้แผงมีช่องตั้งเวลาสี่หลัก แต่ยังไม่รู้ว่ากลไกนี้รอเวลาไหนอยู่"))
    body += "  repeatable: 0\n  alreadyCompletedMessage: %s\n" % q("แผงเฟืองหมุนอยู่แล้ว")
    body += "  conditions:" + rules(gates)
    body += "  actions:" + actions([(SET, "clockwork_set", 0, None),
                                    (HISTORY, "", 0, "Set the Room02 clockwork to the minute after three")])
    lib.write("Assets/Data/Interactions/ClockworkSet_Data.asset", "ClockworkSet_Data", lib.INTERACTION_SCRIPT, body)

    body = "  puzzleId: clockwork_code\n  title: %s\n  question: %s\n  translation: \n  numeric: 1\n" % (
        q("ช่องตั้งเวลาบนแผงเฟือง"), q("ตั้งเวลา 4 หลัก (ชั่วโมงสองหลัก นาทีสองหลัก)\n'กลไกนี้นับสิ่งที่ยังมาไม่ถึง'"))
    body += '  acceptedAnswers:\n  - "0301"\n'
    body += "  conditions:" + rules(gates, secondary=True)
    body += "  successActions: []\n  solvedFlag: clockwork_set\n  failureMessage: %s\n" % q(
        "เฟืองขยับนิดหนึ่งแล้วติดกลับที่เดิม เวลานี้ยังไม่ใช่")
    lib.write("Assets/Data/Puzzles/Clockwork_Code.asset", "Clockwork_Code", lib.PUZZLE_SCRIPT, body)


def edit_interactions():
    path = "Assets/Data/Interactions/DoorR2_Data.asset"
    t = read(path)
    t = replace_once(t, "  conditions:\n  - type: 0\n    targetId: sena_passed\n    amount: 0\n",
                     "  conditions:\n  - type: 0\n    targetId: sena_passed\n    amount: 0\n"
                     "  - type: 0\n    targetId: clockwork_set\n    amount: 0\n")
    t = re.sub(r"(?m)^  failureMessage: .*$", lambda m: "  failureMessage: " + q(
        "ประตูดวงดาวยังปิดสนิท เซนะต้องยอมรับคำตอบของคุณก่อน และแผงเฟืองบนผนังก็ยังหยุดนิ่งอยู่"), t, count=1)
    save(path, t)

    path = "Assets/Data/Interactions/StoneChest_Data.asset"
    t = read(path)
    t = replace_once(t, "ใต้ฝามีรอยขีดนับไว้เป็นขีดๆ... นับได้ร้อยกว่าขีด ราวกับมีใครนับจำนวนคนที่เคยมาถึงตรงนี้",
                     "ใต้ฝามีรอยขีดนับไว้เป็นกลุ่ม กลุ่มละสี่ขีด ทั้งหมดเจ็ดกลุ่ม ราวกับมีใครนับคนกลุ่มหนึ่งที่มาถึงตรงนี้ซ้ำแล้วซ้ำเล่า")
    save(path, t)

    path = "Assets/Data/Interactions/BookshelfA_Data.asset"
    t = read(path)
    t = replace_once(t, "จงถามสมุดทะเบียนบนโต๊ะอ่านหนังสือ'\"",
                     "จงถามสมุดทะเบียนบนโต๊ะอ่านหนังสือ'\\n"
                     "ตำราช่างนาฬิกาเล่มหนึ่งเปิดค้างไว้: 'นาฬิกาพกที่ไขด้วยมือผู้ให้สัญญา จะเดินต่อแม้ทุกเรือนจะหยุด'\"")
    save(path, t)

    path = "Assets/Data/Interactions/ReadingDesk_Data.asset"
    t = read(path)
    t = replace_once(t, "ตู้ทิศตะวันตกก็คือตู้หนังสือใหญ่ทางฝั่งซ้ายของหอนี้นี่เอง\"",
                     "ตู้ทิศตะวันตกก็คือตู้หนังสือใหญ่ทางฝั่งซ้ายของหอนี้นี่เอง\\n"
                     "อีกบรรทัดสะดุดตา: 'ยืม ตำรากลไกดวงดาว โดย อ. เวลส์ · 2 ก.ค. 1951 · ยังไม่คืน'\"")
    save(path, t)


def edit_room():
    path = "Assets/Resources/Knowledge/Rooms/Room02.asset"
    t = read(path)
    assert "clockwork_code" not in t, "already applied"
    t = replace_once(t, '  - "gate"\n', '  - "gate"\n' + "".join("  - %s\n" % q(w) for w in (
        "เฟือง", "ช่องตั้งเวลา", "หีบศิลา", "นาฬิกาพก", "pocket watch", "chest")))
    new_facts = (
        fact("ledger_wells", "สมุดทะเบียนมีบรรทัดว่า 'ยืม ตำรากลไกดวงดาว โดย อ. เวลส์ · 2 ก.ค. 1951 · ยังไม่คืน'",
             "read_ledger", "บันทึกการยืมของ อ. เวลส์", ["สมุดทะเบียน", "อ. เวลส์"], carry=True) +
        fact("chest_tally", "ใต้ฝาหีบศิลามีรอยขีดนับเป็นกลุ่ม กลุ่มละสี่ขีด ทั้งหมดเจ็ดกลุ่ม",
             "inspected_chest_r2", "รอยขีดใต้ฝาหีบศิลา", ["หีบศิลา", "รอยใต้ฝาหีบ"], carry=True) +
        fact("watch_manual", "ตำราช่างนาฬิกาบนตู้หนังสือเขียนว่า 'นาฬิกาพกที่ไขด้วยมือผู้ให้สัญญา จะเดินต่อแม้ทุกเรือนจะหยุด'",
             "inspected_shelf_a", "ตำราช่างนาฬิกา", ["ตำราช่าง", "ตำรานาฬิกา"], carry=True) +
        fact("meaning_of_tomorrow", "เซนะยอมรับคำตอบแล้ว สิ่งที่ทุกคนรอคอยคือวันที่ไม่เคยมาถึง เพราะทันทีที่มาถึง มันก็กลายเป็น 'วันนี้'",
             "sena_passed", "คำตอบที่เซนะยอมรับ", ["คำตอบของเซนะ"], carry=True) +
        fact("clockwork_code", "แผงเฟืองต้องตั้งเป็น 0301 คือหนึ่งนาทีหลังตีสาม เวลาที่คืนนี้ไม่เคยไปถึง",
             "inspected_clockwork", answer=True, protected=["0301", "03:01", "3:01"]))
    t = replace_once(t, "  steps:\n", new_facts + "  steps:\n")

    t = replace_once(t, "    availableWhen:\n    - type: 0\n      targetId: sena_passed\n      amount: 0\n"
                        "    completedWhen:\n    - type: 0\n      targetId: room03_entered\n",
                     "    availableWhen:\n    - type: 0\n      targetId: sena_passed\n      amount: 0\n"
                     "    - type: 0\n      targetId: clockwork_set\n      amount: 0\n"
                     "    completedWhen:\n    - type: 0\n      targetId: room03_entered\n")
    t = replace_once(t, '    explicitHint: "ลองไปดูที่ประตูดวงดาวสิ"\n',
                     '    explicitHint: "ลองไปดูที่ประตูดวงดาวสิ"\n' + lib.step_extra(
                         "ทางออกเหมือนจะอยู่ไม่ไกลแล้วนะ", "ประตูดวงดาวเปิดได้แล้ว เดินผ่านไปได้เลย",
                         "exit", ["ประตูดวงดาว", "ประตู", "gate"]))

    clockwork = step("read_clockwork", "อ่านป้ายใต้แผงเฟืองบนผนังขวาบน", "inspect_clockwork", [], ["inspected_clockwork"], [
        "ผนังห้องนี้มีของแปลกๆ ฝังอยู่นะ", "แผงเฟืองบนผนังดูเหมือนยังขยับอยู่นิดหน่อย",
        "แผงเฟืองบนผนังดูเหมือนยังขยับอยู่นิดหน่อย", "ใต้แผงเฟืองมีป้ายเขียนอะไรไว้ ลองอ่านดู",
        "ไปอ่านป้ายใต้แผงเฟืองบนผนังขวาบน"], "B", ["แผงเฟือง", "เฟือง", "clockwork"])
    setting = step("set_clockwork", "ตั้งเวลาบนแผงเฟืองเป็นเวลาที่ยังมาไม่ถึง", "set_clockwork",
                   ["inspected_clockwork"], ["clockwork_set"], [
                       "ที่นี่มีเรื่องของเวลาเต็มไปหมด", "แผงเฟืองบนผนังมีช่องให้ตั้งค่าอะไรบางอย่าง",
                       "นาฬิกาที่ห้องทำงานหยุดที่ตีสาม ...แผงนี้นับสิ่งที่ยังมาไม่ถึง",
                       "เวลาที่ยังมาไม่ถึง คือเวลาหลังจากที่ทุกเรือนหยุด", "ตั้งเป็น 0301"],
                   "B", ["ช่องตั้งเวลา", "ตั้งเวลา", "แผงเฟือง", "เฟือง", "clockwork"],
                   ["clockwork_wall", "wall_clock_three"])
    # the case-file gate is the second condition of set_clockwork
    setting = setting.replace(
        "    availableWhen:\n    - type: 0\n      targetId: inspected_clockwork\n      amount: 0\n",
        "    availableWhen:\n    - type: 0\n      targetId: inspected_clockwork\n      amount: 0\n"
        "    - type: %d\n      targetId: wall_clock_three\n      amount: 0\n" % CASE_FACT, 1)
    t = replace_once(t, "  - stepId: open_gate\n", clockwork + setting + "  - stepId: open_gate\n")
    save(path, t)


def edit_npcs():
    path = "Assets/Resources/Knowledge/Npcs/Sena.asset"
    t = read(path)
    t = replace_once(t, '    when:\n    - type: 4\n      targetId: "Sena"\n      secondaryId: ""\n      amount: 80\n'
                        '    statement: "ลึกๆ นางเบื่อหน่ายความเงียบของหอสมุด รอยขีดนับใต้ฝาหีบศิลาคือฝีมือนางเอง — นางนับผู้ที่เคยมาถึงหน้าประตู และแอบหวังทุกครั้งว่าคนต่อไปจะตอบได้"\n',
                     '    when:\n    - type: 0\n      targetId: "sena_passed"\n      secondaryId: ""\n      amount: 0\n'
                     '    - type: 0\n      targetId: "evidence.Sena.Room01.door_tally.shared"\n      secondaryId: ""\n      amount: 0\n'
                     '    statement: "รอยขีดนับใต้ฝาหีบศิลาคือฝีมือนางเอง — นางนับคนกลุ่มเดิมสี่คนที่มาถึงหน้าประตูนี้ซ้ำ เจ็ดครั้งแล้ว นางจำหน้าพวกเขาได้ทุกครั้ง และแอบหวังทุกครั้งว่าครั้งนี้จะเป็นครั้งสุดท้าย"\n')
    reactions = (
        "  evidenceReactions:\n"
        "  - factId: door_tally\n    when:\n    - type: 0\n      targetId: sena_passed\n      amount: 0\n"
        "    reply: %s\n    repeatReply: %s\n    relationshipDelta: 0\n"
        "  - factId: door_tally\n    when: []\n    reply: %s\n    repeatReply: %s\n    relationshipDelta: 0\n") % (
        q("...เจ็ดขีดข้างประตูห้องนั้นฤๅ ข้าเองก็มีรอยเช่นนี้ใต้ฝาหีบ เจ้าคงมิได้มาถึงที่นี่เป็นครั้งแรกดอก"),
        q("ข้าเห็นรอยนั้นแล้ว จงถามข้าเถิด หากเจ้ากล้าฟังคำตอบ"),
        q("มนุษย์ เจ้าเอารอยขีดเขียนมาอวดข้าเพื่อสิ่งใด จงตอบปริศนาของข้าให้ได้ก่อนเถิด"),
        q("ข้าบอกแล้ว ตอบปริศนาของข้าก่อน"))
    if "  evidenceReactions: []\n" in t:
        t = replace_once(t, "  evidenceReactions: []\n", reactions)
    else:
        t = replace_once(t, "  givesHints: 0\n", reactions + "  givesHints: 0\n")
    save(path, t)

    path = "Assets/Resources/Knowledge/Npcs/Alice.asset"
    t = read(path)
    learned = ""
    for fid in ("ledger_wells", "chest_tally", "watch_manual", "meaning_of_tomorrow"):
        learned += ('  - factId: "%s"\n    when:\n    - type: 0\n      targetId: "evidence.Alice.Room02.%s.shared"\n'
                    '      secondaryId: ""\n      amount: 0\n') % (fid, fid)
    learned += ('  - factId: "clockwork_code"\n    when:\n    - type: 0\n      targetId: "inspected_clockwork"\n'
                '      secondaryId: ""\n      amount: 0\n')
    t = replace_once(t, "  forbiddenFactIds: []\n", learned + "  forbiddenFactIds: []\n")
    save(path, t)


def edit_scene():
    path = "Assets/Scenes/Room02.unity"
    t = read(path)
    nl = "\r\n" if "\r\n" in t else "\n"
    old = "  interactionData: {fileID: 11400000, guid: d1b2c3d4e5f6478a9b0c1d2e3f4a5b90, type: 2}" + nl
    t = replace_once(t, old, old + ("  followUpInteraction: %s\n  followUpWhenFlag: inspected_clockwork\n"
                                    % lib.ref("ClockworkSet_Data")).replace("\n", nl))
    save(path, t)


if __name__ == "__main__":
    create()
    edit_interactions()
    edit_room()
    edit_npcs()
    edit_scene()
