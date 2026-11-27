"""Story v2 phase 7: Room04 (the study at 02:59), the truth board and the endings.

Run once from the repository root after tools/art/room01.py with ROOM01_THREE_AM=1
and tools/art/pocket_watch.py: python tools/content/room04_story_v2.py
"""
import io
import os
import re
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import room01_story_v2 as lib  # noqa: E402
from room01_story_v2 import q, rules, actions, read, save, replace_once, fact, step, SET, HISTORY, HAS  # noqa: E402

sys.path.insert(0, os.path.join(lib.ROOT, "tools", "art"))
import scenelib  # noqa: E402

ADD_ITEM, HAS_ITEM, CASE_FACT = 2, 2, 14
ITEM_SCRIPT = "70365c1fd108b2b4d9cd7c4bd738249b"
ROOM_SCRIPT = "a1b2c3d4e5f6478a9b0c1d2e3f4a5b60"
DEDUCTION_SCRIPT = "4a145469a2df4a5fb1bc22cdb430eca6"
DIALOGUE_SCRIPT = lib.DIALOGUE_SCRIPT
BG_GUID = "5704a1c0de0c4a0b9d1e2f3a4b5c6d0b"
WATCH_PNG_GUID = "5704a1c0de0c4a0b9d1e2f3a4b5c6d0c"
SCENE_GUID = "5704a1c0de0c4a0b9d1e2f3a4b5c6d03"
lib.G.update({
    "pocket_watch": "5704a1c0de0c4a0b9d1e2f3a4b5c6d01",
    "Room04": "5704a1c0de0c4a0b9d1e2f3a4b5c6d02",
    "TallyMarks_R4_Data": "5704a1c0de0c4a0b9d1e2f3a4b5c6d04",
    "Desk_R4_Data": "5704a1c0de0c4a0b9d1e2f3a4b5c6d05",
    "Drawer_R4_Data": "5704a1c0de0c4a0b9d1e2f3a4b5c6d06",
    "PocketWatch_R4_Data": "5704a1c0de0c4a0b9d1e2f3a4b5c6d07",
    "TruthBoard_R4_Data": "5704a1c0de0c4a0b9d1e2f3a4b5c6d08",
    "Painting_R4_Data": "5704a1c0de0c4a0b9d1e2f3a4b5c6d09",
    "Door_R4_Data": "5704a1c0de0c4a0b9d1e2f3a4b5c6d0d",
    "Room04_Truth": "5704a1c0de0c4a0b9d1e2f3a4b5c6d0e",
    "Ending_TrueMorning": "5704a1c0de0c4a0b9d1e2f3a4b5c6d0f",
    "Ending_PartialDawn": "5704a1c0de0c4a0b9d1e2f3a4b5c6d10",
    "Ending_Loop": "5704a1c0de0c4a0b9d1e2f3a4b5c6d11",
})
P = lib.ROOT


def guid_of(path):
    return re.search(r"guid: (\w+)", read(path + ".meta")).group(1)


def copy_meta(src_meta, dst, guid):
    t = read(src_meta)
    t = re.sub(r"(?m)^guid: \w+", "guid: " + guid, t, count=1)
    io.open(os.path.join(P, dst + ".meta"), "w", encoding="utf-8", newline="").write(t)


# ------------------------------------------------------------------ art + item
def art_and_item():
    shutil.copy(os.path.join(P, "tools/art/Room04_Study_ThreeAM.png"),
                os.path.join(P, "Assets/Art/Backgrounds/Room04_Study_ThreeAM.png"))
    copy_meta("Assets/Art/Backgrounds/Room01_Study_Dark.png.meta", "Assets/Art/Backgrounds/Room04_Study_ThreeAM.png", BG_GUID)
    assert os.path.exists(os.path.join(P, "Assets/Art/Items/pocket_watch.png")), "run tools/art/pocket_watch.py"
    copy_meta("Assets/Art/Items/winding_key.png.meta", "Assets/Art/Items/pocket_watch.png", WATCH_PNG_GUID)
    body = ("  itemId: pocket_watch\n  displayName: %s\n  description: %s\n"
            "  image: {fileID: 21300000, guid: %s, type: 3}\n  horizontalFrames: 1\n") % (
        q("นาฬิกาพก"), q("นาฬิกาพกของ อ. เวลส์ เข็มวินาทียังเดินอยู่"), WATCH_PNG_GUID)
    lib.write("Assets/Data/Items/pocket_watch.asset", "pocket_watch", ITEM_SCRIPT, body)


# ------------------------------------------------------------------ interactions
def interaction(name, iid, display, message, failure, repeatable, conds, acts, extra=""):
    body = "  interactionId: %s\n  displayName: %s\n  interactionMessage: %s\n  failureMessage: %s\n" % (
        iid, q(display), q(message), q(failure))
    body += "  repeatable: %d\n  alreadyCompletedMessage: \"\"\n" % repeatable
    body += "  conditions:" + rules(conds)
    body += "  actions:" + actions(acts)
    body += extra
    lib.write("Assets/Data/Interactions/%s.asset" % name, name, lib.INTERACTION_SCRIPT, body)


def create_interactions():
    interaction("TallyMarks_R4_Data", "inspect_tally_r4", "รอยขีดข้างประตู",
                "รอยขีดข้างประตูกลายเป็นแปดเส้นแล้ว\nเส้นสุดท้ายยังสด ขอบวอลเปเปอร์ยังไม่ทันซีด ...แต่ไม่มีใครในพวกเราจำได้ว่าขีดมัน",
                "", 1, [], [(SET, "noticed_new_tally", 0, None)])
    interaction("Desk_R4_Data", "compare_handwriting", "สมุดบันทึกบนโต๊ะ",
                "สมุดบันทึกบนโต๊ะเปิดค้างไว้ หน้าล่าสุดเขียนว่า 'ถ้ายังออกไปไม่ได้ อย่าลืมนับคืน'\n"
                "คุณเทียบกับข้อความหลังภาพวาด... ตัวอักษรเอียงแบบเดียวกัน ขีดหางแบบเดียวกัน\nนี่คือลายมือของคุณเอง",
                "สมุดบันทึกบนโต๊ะเปิดค้างไว้ ลายมือดูคุ้นตา แต่ยังไม่มีอะไรให้เทียบ",
                1, [(CASE_FACT, "painting_arrow", 0)], [(SET, "compared_handwriting", 0, None)])
    interaction("Drawer_R4_Data", "open_drawer_r4", "ลิ้นชัก",
                "แม่กุญแจหลุดออกง่ายๆ ราวกับรู้ว่าคุณจะกลับมา ในลิ้นชักมีนาฬิกาพกเรือนหนึ่ง\n"
                "ฝาด้านในสลักว่า 'อ. เวลส์' และเข็มวินาทียังเดินอยู่ ...เรือนเดียวในบ้านนี้ที่ไม่เคยหยุด",
                "", 0, [], [(SET, "found_pocket_watch", 0, None), (ADD_ITEM, "pocket_watch", 0, None),
                            (HISTORY, "", 0, "Found Arthur Wells' pocket watch in Room04")],
                "  popupItemId: pocket_watch\n  popupItemName: %s\n  popupItemDescription: %s\n" % (
                    q("นาฬิกาพก"), q("นาฬิกาพกของ อ. เวลส์ เข็มวินาทียังเดินอยู่")))
    interaction("PocketWatch_R4_Data", "wind_pocket_watch", "นาฬิกาพก",
                "ที่ไขลานจากกล่องดนตรีพอดีกับนาฬิกาพกอย่างประหลาด คุณไขมันช้าๆ\n"
                "เสียงติ๊กดังชัดขึ้น นาฬิกาบนผนังสั่นเบาๆ ตอบรับ เหมือนเวลาทั้งห้องเพิ่งได้ยินมัน",
                "นาฬิกาพกเดินช้าลงเรื่อยๆ เหมือนต้องการให้ใครไขลาน",
                0, [(HAS_ITEM, "pocket_watch", 0), (HAS_ITEM, "winding_key", 0)],
                [(SET, "pocket_watch_running", 0, None), (HISTORY, "", 0, "Wound the pocket watch in Room04")])
    interaction("TruthBoard_R4_Data", "open_truth_board", "นาฬิกาแขวน 02:59",
                "เข็มนาฬิกาแขวนชี้ 02:59 และสั่นอยู่ตรงนั้น\nคุณรวบรวมทุกอย่างที่รู้มา ...ถึงเวลาสรุปความจริงของคืนนี้",
                "นาฬิกาแขวนชี้ 02:59 เข็มสั่นเหมือนรออะไรสักอย่าง ...ในห้องนี้ยังมีของที่ยังเดินอยู่ไหมนะ",
                1, [(HAS, "pocket_watch_running", 0)], [(SET, "truth_board_opened", 0, None)],
                "  deductionBoard: %s\n" % lib.ref("Room04_Truth"))
    interaction("Painting_R4_Data", "inspect_painting_r4", "ภาพวาด",
                "ภาพวาดปราสาทใต้แสงจันทร์แขวนตรงแล้ว ด้านหลังยังมีข้อความเดิม\n'ถ้ายังออกไปไม่ได้ ลองตรวจขอบโต๊ะทำงานให้ดี ฉันซ่อนไว้ตรงนั้น'",
                "", 1, [], [(SET, "inspected_painting_r4", 0, None)])
    interaction("Door_R4_Data", "door_r4", "ประตู",
                "ประตูเปิดออก", "ลูกบิดหมุนได้ แต่ประตูไม่ยอมเปิด นอกหน้าต่างยังมืดสนิท\n...คืนนี้ยังไม่จบ",
                1, [(HAS, "night_ended", 0)], [])


# ------------------------------------------------------------------ room knowledge
def create_room():
    hints = {
        "notice_new_tally": ["ห้องนี้เหมือนเดิมเป๊ะ ...หรือไม่เหมือน?", "ลองดูข้างประตูอีกทีสิ",
                             "รอยขีดข้างประตูที่เคยนับไว้ ตอนนี้นับได้เท่าเดิมไหม", "นับรอยขีดข้างประตูใหม่อีกครั้ง",
                             "รอยขีดกลายเป็นแปดเส้น มีเส้นใหม่เพิ่มมา"],
        "compare_handwriting": ["ข้อความแรกที่เราเจอ ใครเป็นคนเขียนกันนะ", "บนโต๊ะมีสมุดบันทึกเปิดค้างอยู่",
                                "ลายมือหลังภาพวาดกับในสมุดบนโต๊ะ ลองเทียบกันดู", "อ่านสมุดบันทึกบนโต๊ะแล้วเทียบกับข้อความหลังภาพ",
                                "สมุดบนโต๊ะกับข้อความหลังภาพเป็นลายมือเดียวกัน ลายมือของเธอเอง"],
        "find_pocket_watch": ["ในห้องนี้มีเสียงติ๊กแผ่วๆ มาจากไหนสักแห่ง", "ลิ้นชักที่เราเคยเปิด ลองดูอีกทีสิ",
                              "ตำราในหอสมุดพูดถึงนาฬิกาพกที่ไม่เคยหยุด ...ลิ้นชักอาจมีอะไรใหม่", "เปิดลิ้นชักข้างโต๊ะอีกครั้ง",
                              "ในลิ้นชักมีนาฬิกาพกที่ยังเดินอยู่"],
        "wind_pocket_watch": ["นาฬิกาพกเหมือนจะเดินช้าลงนะ", "ของที่เราเก็บมาจากห้องก่อนอาจใช้กับมันได้",
                              "ที่ไขลานจากกล่องดนตรีกับนาฬิกาพก น่าจะเข้ากันได้", "ใช้ที่ไขลานไขนาฬิกาพก",
                              "เอาที่ไขลานจากกล่องดนตรีไปไขนาฬิกาพก"],
        "open_truth_board": ["ถึงเวลาคิดแล้วว่าทั้งหมดนี้แปลว่าอะไร", "นาฬิกาบนผนังเหมือนกำลังรออะไรสักอย่าง",
                             "ตอนนี้มีนาฬิกาที่ยังเดินแล้ว ลองกลับไปที่นาฬิกาแขวน", "ไปที่นาฬิกาแขวนเพื่อสรุปความจริง",
                             "ที่นาฬิกาแขวน ตอบคำถามทั้งสี่ข้อพร้อมแนบหลักฐาน"],
    }
    steps = (
        step("notice_new_tally", "นับรอยขีดข้างประตูอีกครั้ง", "inspect_tally_r4", [], ["noticed_new_tally"],
             hints["notice_new_tally"], "A", ["รอยขีด", "tally"]) +
        step("compare_handwriting", "เทียบลายมือในสมุดบันทึกกับข้อความหลังภาพวาด", "compare_handwriting", [],
             ["compared_handwriting"], hints["compare_handwriting"], "A", ["ลายมือ", "สมุดบันทึก", "handwriting"],
             ["painting_arrow", "journal_handwriting"]).replace(
            "    availableWhen: []\n",
            "    availableWhen:\n    - type: %d\n      targetId: painting_arrow\n      amount: 0\n" % CASE_FACT, 1) +
        step("find_pocket_watch", "เปิดลิ้นชักที่เคยไขด้วยรหัส", "open_drawer_r4", [], ["found_pocket_watch"],
             hints["find_pocket_watch"], "B", ["ลิ้นชัก", "นาฬิกาพก", "drawer"], ["watch_manual"]) +
        step("wind_pocket_watch", "ไขนาฬิกาพกด้วยที่ไขลานจากกล่องดนตรี", "wind_pocket_watch", [],
             ["pocket_watch_running"], hints["wind_pocket_watch"], "B", ["นาฬิกาพก", "ไขลาน", "pocket watch"],
             ["pocket_watch_found"]).replace(
            "    availableWhen: []\n",
            "    availableWhen:\n    - type: %d\n      targetId: pocket_watch\n      amount: 0\n"
            "    - type: %d\n      targetId: winding_key\n      amount: 0\n" % (HAS_ITEM, HAS_ITEM), 1) +
        step("open_truth_board", "สรุปความจริงของคืนนี้ที่นาฬิกาแขวน", "open_truth_board", ["pocket_watch_running"],
             ["truth_board_opened"], hints["open_truth_board"], "exit", ["นาฬิกาแขวน", "ความจริง", "สรุป"]))
    facts = (
        fact("journal_handwriting", "สมุดบันทึกบนโต๊ะทำงานเขียนว่า 'ถ้ายังออกไปไม่ได้ อย่าลืมนับคืน' ลายมือดูคุ้นตาอย่างประหลาด",
             "room04_entered", "สมุดบันทึกบนโต๊ะ", ["สมุดบันทึก"]) +
        fact("eighth_mark", "รอยขีดข้างประตูกลายเป็นแปดเส้น เส้นใหม่ยังสด ทั้งที่ไม่มีใครในพวกเราจำได้ว่าขีดมัน",
             "noticed_new_tally", "รอยขีดเส้นที่แปด", ["เส้นที่แปด"]) +
        fact("same_handwriting", "ลายมือหลังภาพวาดกับในสมุดบันทึกเป็นลายมือเดียวกัน คือลายมือของผมเอง",
             "compared_handwriting", "ลายมือเดียวกัน", ["ลายมือ"]) +
        fact("pocket_watch_found", "ในลิ้นชักมีนาฬิกาพกสลักชื่อ 'อ. เวลส์' เข็มวินาทียังเดิน เป็นเรือนเดียวในบ้านที่ไม่เคยหยุด",
             "found_pocket_watch", "นาฬิกาพกของ อ. เวลส์", ["นาฬิกาพก"]))
    sounds = re.search(r"(?ms)^  sounds:\n.*?(?=^  hauntedDrone)", read("Assets/Resources/Knowledge/Rooms/Room01.asset")).group(0)
    terms = ("รอยขีด", "ลายมือ", "สมุดบันทึก", "ลิ้นชัก", "นาฬิกาพก", "นาฬิกาแขวน", "ภาพวาด", "ประตู",
             "tally", "handwriting", "pocket watch", "clock")
    body = ("  roomId: Room04\n  enteredFlag: room04_entered\n  roomName: %s\n  companionScenario: {fileID: 0}\n"
            "  gameplayTerms:\n%s  roomDescription: %s\n  background: {fileID: 21300000, guid: %s, type: 3}\n%s"
            "  hauntedDrone: 0\n  facts:\n%s  steps:\n%s") % (
        q("ห้องทำงานตอนตีสาม"), "".join("  - %s\n" % q(t) for t in terms),
        q("ห้องทำงานห้องแรก แต่เป็นตอน 02:59 แสงจันทร์สว่างกว่าเดิม ภาพวาดแขวนตรง โซ่ที่ประตูหายไป นาฬิกาแขวนชี้ 02:59 และสั่นอยู่กับที่ "
          "ข้างประตูมีรอยขีดแปดเส้น บนโต๊ะทำงานมีสมุดบันทึกเปิดค้าง ลิ้นชักข้างโต๊ะยังคล้องแม่กุญแจเดิม อลิซ รินะ และสเตลอยู่ในห้องด้วย"),
        BG_GUID, sounds, facts, steps)
    lib.write("Assets/Resources/Knowledge/Rooms/Room04.asset", "Room04", ROOM_SCRIPT, body)

    # Room03 clues the board asks for must stay in the case file
    path = "Assets/Resources/Knowledge/Rooms/Room03.asset"
    t = read(path)
    t = replace_once(t, '      targetId: "saw_mirror_message"\n      secondaryId: ""\n      amount: 0\n    isPuzzleAnswer: 0\n',
                     '      targetId: "saw_mirror_message"\n      secondaryId: ""\n      amount: 0\n    isPuzzleAnswer: 0\n'
                     '    canShareAsEvidence: 1\n    evidenceTitle: "ข้อความบนกระจก"\n    carryAcrossRooms: 1\n')
    save(path, t)


# ------------------------------------------------------------------ truth board
def option(oid, text, correct, evidence, feedback=""):
    s = "    - optionId: %s\n      text: %s\n      correct: %d\n      acceptedEvidence:\n" % (oid, q(text), 1 if correct else 0)
    s += "".join("      - %s\n" % e for e in evidence) if evidence else ""
    if not evidence:
        s = s.replace("      acceptedEvidence:\n", "      acceptedEvidence: []\n")
    s += "      wrongFeedback: %s\n" % q(feedback)
    return s


def question(qid, prompt, options):
    return "  - questionId: %s\n    prompt: %s\n    options:\n%s    requiredEvidenceCount: 2\n" % (qid, q(prompt), "".join(options))


def dialogue(name, lines):
    body = "  dialogueId: %s\n  speakerId: Lily\n  speakerName: %s\n  lines:\n%s  choices: []\n" % (
        name.lower(), q("ลิลี่"), "".join("  - %s\n" % q(l) for l in lines))
    lib.write("Assets/Data/Dialogue/%s.asset" % name, name, DIALOGUE_SCRIPT, body)


def create_board():
    dialogue("Ending_TrueMorning", [
        "...คุณพ่อเคยบอกว่าจะกลับก่อนนาฬิกาตีสาม",
        "[นาฬิกาพกในมือคุณยังเดิน ติ๊ก ติ๊ก ...เรือนเดียวที่พ่อของเธอพกไปตลอดทาง]",
        "[สเตลร้องเบาๆ: 'หลับเถิดนะ พรุ่งนี้ใครสักคนจะกลับมา']",
        "[อลิซ: '...น้องชายฉันก็รออยู่แบบเธอ ถ้าคืนนี้ไม่จบ เขาจะต้องรอแบบนั้นไปตลอด']",
        "...ถ้าหนูหลับ พรุ่งนี้จะมาจริงๆ ใช่ไหมคะ",
        "[เข็มนาฬิกาบนผนังขยับเป็น 03:01 ...เป็นครั้งแรกในรอบห้าสิบปี]",
    ])
    dialogue("Ending_PartialDawn", [
        "...พรุ่งนี้มาจริงๆ ด้วย",
        "[แสงเช้าลอดหน้าต่าง นาฬิกาทุกเรือนเดินต่อ]",
        "[แต่เมื่อคุณหันไปทางโซฟา ที่ที่รินะเคยนั่ง ...ว่างเปล่า]",
        "[ไม่มีใครจำนามสกุลของเธอได้อีกแล้ว]",
    ])
    dialogue("Ending_Loop", [
        "...ยังไม่ใช่ค่ะ",
        "[นาฬิกาบนผนังตีสาม เสียงดังก้องไปทั้งบ้าน]",
        "[ทุกอย่างมืดลง แล้วคุณก็ได้ยินเสียงติ๊กของนาฬิกาพกอีกครั้ง]",
    ])

    q1 = question("q1", "ใครเขียนข้อความหลังภาพวาด?", [
        option("me", "ตัวผมเองในรอบก่อน", True,
               ["same_handwriting", "door_tally", "chest_tally", "eighth_mark", "secret:Sena.sena_tally"]),
        option("arthur", "อาร์เธอร์ เวลส์ เจ้าของห้อง", False, ["family_photo", "ledger_wells"],
               "ไม่ใช่อาร์เธอร์... ลายมือนั่นของผมเอง ดูรอยขีดกับสมุดบนโต๊ะอีกที"),
        option("alice", "อลิซ", False, [], "ไม่ใช่อลิซ... ลายมือนั่นของผมเอง ดูรอยขีดกับสมุดบนโต๊ะอีกที"),
        option("sena", "เซนะ", False, ["chest_tally"], "ไม่ใช่นางฟ้า... นางแค่นับเรา ลายมือนั่นของผมเอง"),
    ])
    q2 = question("q2", "ใครหยุดนาฬิกาทุกเรือนไว้ที่ตีสาม?", [
        option("lily", "ลิลี่ เด็กหญิงในภาพวาด", True,
               ["wall_clock_three", "stopped_clock", "secret:Stelle.stelle_saw_girl", "mirror_message"]),
        option("sena", "เซนะ", False, ["chest_tally", "meaning_of_tomorrow"],
               "ไม่ใช่เซนะ... นางเฝ้าประตู ไม่ได้เฝ้าเวลา นาฬิกาหยุดทุกห้องที่เด็กคนนั้นเคยอยู่"),
        option("rina", "รินะ", False, [], "ไม่ใช่รินะ... ใครกันที่เขียนบนกระจกว่าเพลงของหนูหายไป"),
    ])
    q3 = question("q3", "ทำไมคืนนี้ถึงไม่จบ?", [
        option("waiting", "ลิลี่ยังรอพ่อที่สัญญาว่าจะกลับก่อนตีสาม", True,
               ["family_photo", "ledger_wells", "floor_papers_1951", "girl_portrait", "secret:Rina.rina_forgetting"]),
        option("revenge", "ผีต้องการแก้แค้น", False, ["mirror_message"],
               "ไม่ใช่การแก้แค้น... หลังรูปถ่ายบนตู้เขียนว่า 'พ่อจะกลับก่อนตีสาม'"),
        option("trapped", "เซนะขังเราไว้", False, ["chest_tally"],
               "เซนะไม่ได้ขังเรา... ใครกันที่ยังรอใครอยู่ในบ้านหลังนี้"),
    ])
    q4 = question("q4", "ต้องทำอะไรให้เช้ามาถึง?", [
        option("tell_her", "บอกลิลี่ว่าการรอจบได้แล้ว และพรุ่งนี้มีคนกลับมา", True,
               ["flag:alice_brother_unlocked", "flag:lullaby_finished", "flag:pocket_watch_running", "meaning_of_tomorrow"]),
        option("break", "ทำลายนาฬิกาทุกเรือน", False, ["wall_clock_three"],
               "ทำลายนาฬิกาไม่ช่วยอะไร... นาฬิกาพกที่ยังเดินคือคำตอบ"),
        option("run", "หนีออกทางประตูให้ทันก่อนตีสาม", False, [],
               "หนีไม่พ้นหรอก... เราลองหนีมาเจ็ดคืนแล้ว"),
    ])
    labels = [("flag:alice_brother_unlocked", "เรื่องน้องชายของอลิซ"), ("flag:lullaby_finished", "เพลงกล่อมที่เล่นจนจบ"),
              ("flag:pocket_watch_running", "นาฬิกาพกที่ยังเดิน"), ("secret:Sena.sena_tally", "เซนะนับพวกเราเจ็ดครั้ง"),
              ("secret:Stelle.stelle_saw_girl", "สเตลเห็นเด็กหญิงหน้ากระจก"),
              ("secret:Rina.rina_forgetting", "รินะลืมตัวเองไปทีละนิด")]

    def epi(npc, close, distant):
        return "    - npcId: %s\n      closeAtLeast: 60\n      closeLine: %s\n      distantLine: %s\n" % (npc, q(close), q(distant))

    def ending(eid, required, conds, acts, scene, loops, ends, card, epilogues=""):
        s = "  - endingId: %s\n    requiredCorrect: [%s]\n    conditions:%s    actions:%s" % (
            eid, ", ".join(required), rules(conds, "    "), actions(acts, "    "))
        s += "    scene: %s\n    loopsBack: %d\n    endsGame: %d\n    closingCard: %s\n" % (
            lib.ref(scene), 1 if loops else 0, 1 if ends else 0, q(card))
        s += "    epilogues:%s" % ("\n" + epilogues if epilogues else " []\n")
        return s

    endings = (
        ending("true_morning", ["q1", "q2", "q3", "q4"], [(HAS, "alice_brother_unlocked", 0)],
               [(SET, "night_ended", 0, None), (SET, "ending.true_morning", 0, None)], "Ending_TrueMorning", False, True,
               "เช้าวันใหม่\n\nทุกคนลืมตาขึ้นในเช้าวันที่ 4 กรกฎาคม 2001\nและในบ้านหลังนั้น นาฬิกาทุกเรือนเดินต่อไปอย่างเงียบๆ\n\n— จบ —",
               epi("Alice", "[อลิซยิ้มน้อยๆ เป็นครั้งแรก: '...ขอบใจนะ ไปถึงบ้านแล้วจะโทรหา']",
                   "[อลิซพยักหน้าสั้นๆ แล้วรีบเดินกลับบ้าน]") +
               epi("Rina", "[รินะ: 'รินะ ทาคาฮาชิ ...ฉันจำนามสกุลตัวเองได้แล้ว ขอบใจที่ไม่ทิ้งกัน']",
                   "[รินะมองท้องฟ้าอยู่นาน แล้วพึมพำชื่อตัวเองซ้ำๆ]") +
               epi("Stelle", "[สเตล: 'ครั้งหน้าสเตลจะร้องเพลงนั้นให้ฟังทั้งเพลงเลยนะคะ!']",
                   "[สเตลเกาะแขนรินะแน่น แล้วพึมพำขอบคุณเบาๆ]")) +
        ending("partial_dawn", ["q2", "q3", "q4"], [],
               [(SET, "night_ended", 0, None), (SET, "ending.partial_dawn", 0, None)], "Ending_PartialDawn", False, True,
               "รุ่งสางที่ไม่ครบ\n\nเช้ามาถึงแล้ว ...แต่ไม่ใช่สำหรับทุกคน\n\n— จบ —") +
        ending("loop_again", [], [], [], "Ending_Loop", True, False,
               "นาฬิกาตีสาม...\nคุณลืมตาขึ้นในห้องทำงานอีกครั้ง"))

    body = "  deductionId: room04_truth\n  title: %s\n  questions:\n%s  evidenceLabels:\n%s  endings:\n%s" % (
        q("ความจริงของคืนนี้"), q1 + q2 + q3 + q4,
        "".join("  - evidenceId: %s\n    title: %s\n" % (i, q(t)) for i, t in labels), endings)
    lib.write("Assets/Data/Story/Room04_Truth.asset", "Room04_Truth", DEDUCTION_SCRIPT, body)


# ------------------------------------------------------------------ registration
def register():
    path = "Assets/Resources/GameDefinition.asset"
    t = read(path)
    t = replace_once(t, "  - {fileID: 11400000, guid: 723b319043a84ee69e729e0e5b033dbf, type: 2}\n  npcs:",
                     "  - {fileID: 11400000, guid: 723b319043a84ee69e729e0e5b033dbf, type: 2}\n  - %s\n  npcs:" % lib.ref("Room04"))
    t = replace_once(t, "  - {fileID: 11400000, guid: 965f1174d270d1c429eeb3b9b124d138, type: 2}\n",
                     "  - {fileID: 11400000, guid: 965f1174d270d1c429eeb3b9b124d138, type: 2}\n  - %s\n" % lib.ref("pocket_watch"))
    save(path, t)

    path = "ProjectSettings/EditorBuildSettings.asset"
    t = read(path)
    nl = "\r\n" if "\r\n" in t else "\n"
    old = "    guid: fe49be172aba4c93878008f33ed56d9d" + nl
    t = replace_once(t, old, old + ("  - enabled: 1\n    path: Assets/Scenes/Room04.unity\n    guid: %s\n" % SCENE_GUID).replace("\n", nl))
    save(path, t)

    path = "Assets/Data/Interactions/DoorR3_Data.asset"
    t = read(path)
    t = replace_once(t, '  transitionScene: ""\n', '  transitionScene: "Room04"\n')
    t = replace_once(t, "  endsDemo: 1\n", "  endsDemo: 0\n")
    t = re.sub(r"(?m)^  transitionMessage: .*$", lambda m: "  transitionMessage: " + q(
        "ประตูเปิดออกสู่ทางเดินมืดสนิท...\nเสียงกล่องดนตรีแผ่วลงข้างหลัง ทางเดินพาคุณวกกลับมา\n...ห้องที่คุ้นเคยที่สุด"), t, count=1)
    save(path, t)


# ------------------------------------------------------------------ scene
def clone_npc(src, dst, name, parent_tr, x, y):
    go = src.gameobject_by_name(name)
    ids = [go] + src.components(go)
    mapping = {old: dst.new_id() for old in ids}
    tr_new = None
    for old in ids:
        d = src.get(old)
        for o, n in mapping.items():
            d = re.sub(r"(?<=&)%d\b|(?<=fileID: )%d\b" % (o, o), str(n), d)
        if d.startswith("--- !u!4 "):
            tr_new = mapping[old]
            d = re.sub(r"m_Father: \{fileID: \d+\}", "m_Father: {fileID: %d}" % parent_tr, d)
            d = re.sub(r"m_LocalPosition: \{[^}]*\}", "m_LocalPosition: {x: %s, y: %s, z: 0}" % (scenelib.fmt(x), scenelib.fmt(y)), d)
        dst.append(d)
    order = dst.add_child(parent_tr, tr_new)
    dst.set(tr_new, re.sub(r"m_RootOrder: \d+", "m_RootOrder: %d" % order, dst.get(tr_new)))
    return mapping[go]


def set_events(scene, go, event_names):
    refs = "".join("  - {fileID: 11400000, guid: %s, type: 2}\n" % guid_of("Assets/Data/Events/%s.asset" % e)
                   for e in event_names)
    for c in scene.components(go):
        d = scene.get(c)
        if "guid: %s" % scenelib.SCRIPT["NpcEventController"] in d:
            d = re.sub(r"(?ms)^  events:\n(?:  - \{[^}]*\}\n)+", "  events:\n" + refs, d, count=1)
            scene.set(c, d)
            return
    raise AssertionError("no event controller on " + str(go))


def set_interaction(scene, name, data, follow=None):
    go = scene.gameobject_by_name(name)
    for c in scene.components(go):
        d = scene.get(c)
        if "interactionData:" in d:
            d = re.sub(r"interactionData: \{[^}]*\}", "interactionData: " + lib.ref(data), d)
            d = re.sub(r"(?m)^  followUpInteraction: .*\n", "", d)
            d = re.sub(r"(?m)^  followUpWhenFlag: .*\n", "", d)
            d = re.sub(r"(?m)^  finalInteraction: .*\n", "", d)
            d = d.rstrip("\n") + "\n  followUpInteraction: %s\n  followUpWhenFlag: \n" % (
                lib.ref(follow) if follow else "{fileID: 0}")
            scene.set(c, d)
            return
    raise AssertionError(name)


def create_scene():
    src = os.path.join(P, "Assets/Scenes/Room01.unity")
    dst = os.path.join(P, "Assets/Scenes/Room04.unity")
    assert not os.path.exists(dst)
    shutil.copy(src, dst)
    copy_meta("Assets/Scenes/Room01.unity.meta", "Assets/Scenes/Room04.unity", SCENE_GUID)
    s = scenelib.Scene(dst)
    s.docs = [d.replace("roomBackground: {fileID: 21300000, guid: 5cf722e816c54ff5a0704b0968fe5701, type: 3}",
                        "roomBackground: {fileID: 21300000, guid: %s, type: 3}" % BG_GUID) for d in s.docs]
    s.remove_gameobject(s.gameobject_by_name("DoorChain"))
    set_interaction(s, "TallyMarks", "TallyMarks_R4_Data")
    set_interaction(s, "Desk", "Desk_R4_Data")
    set_interaction(s, "Drawer", "Drawer_R4_Data", "PocketWatch_R4_Data")
    set_interaction(s, "WallClock", "TruthBoard_R4_Data")
    set_interaction(s, "Painting", "Painting_R4_Data")
    set_interaction(s, "Door", "Door_R4_Data")
    set_events(s, s.gameobject_by_name("Alice"), ["Alice_Chatter_Event", "Alice_Brother_Event", "Alice_Homesick_Event"])

    r3 = scenelib.Scene(os.path.join(P, "Assets/Scenes/Room03.unity"))
    characters = s.transform_of(s.gameobject_by_name("Characters"))
    rina = clone_npc(r3, s, "Rina", characters, 3.6, -1.7)
    stelle = clone_npc(r3, s, "Stelle", characters, 5.8, -1.7)
    set_events(s, rina, ["Rina_Chatter_Event"])
    set_events(s, stelle, ["Stelle_Chatter_Event"])
    s.save()


if __name__ == "__main__":
    os.makedirs(os.path.join(P, "Assets/Data/Story"), exist_ok=True)
    art_and_item()
    create_interactions()
    create_room()
    create_board()
    register()
    create_scene()
