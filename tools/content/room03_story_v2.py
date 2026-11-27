"""Story v2 phase 6: Room03 content (docs/IMPLEMENTATION_PLAN_TH.md 5.4).

Run once from the repository root: python tools/content/room03_story_v2.py
Reuses the helpers of room01_story_v2.py. The exit still ends the demo; it
moves to Room04 in phase 7, when that scene exists.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import room01_story_v2 as lib  # noqa: E402
from room01_story_v2 import q, rules, actions, read, save, replace_once, fact, step, SET, HISTORY, HAS  # noqa: E402

sys.path.insert(0, os.path.join(lib.ROOT, "tools", "art"))
import scenelib  # noqa: E402

HAS_ITEM, CHANGE_GOAL, CHANGE_EMOTION = 2, 6, 9
EMOTION_AT_MOST, REL_AT_LEAST = 11, 4
STALLED_CLIP = "5703a1c0de0c4a0b9d1e2f3a4b5c6d0a"
FULL_CLIP = "80ebadfe7d154befbab182837d807189"
lib.G.update({
    "MusicBoxFinish_R3_Data": "5703a1c0de0c4a0b9d1e2f3a4b5c6d01",
    "ToyChest_R3_Data": "5703a1c0de0c4a0b9d1e2f3a4b5c6d02",
})
scenelib.SCRIPT["NpcNeedController"] = "d4e5f6a7b8c9412dab3c4d5e6f7a8b9c"


def emotion_action(amount, indent):
    return ('%s- type: %d\n%s  targetId: "Stelle"\n%s  secondaryId: "fear"\n%s  amount: %d\n%s  text: ""\n'
            % (indent, CHANGE_EMOTION, indent, indent, indent, amount, indent))


def create():
    body = "  interactionId: open_toy_chest\n  displayName: %s\n  interactionMessage: %s\n  failureMessage: %s\n" % (
        q("หีบของเล่น"),
        q("ในหีบของเล่นมีตุ๊กตาผ้าเก่าๆ กับภาพวาดสีเทียนของเด็ก: 'หนูกับพ่อที่ปราสาทพระจันทร์'\n"
          "ใต้ภาพมีโน้ตเพลงกล่อมเด็กแผ่นหนึ่ง ท่อนสุดท้ายถูกฉีกหายไป"),
        q("ฝาหีบของเล่นฝืดนิดหน่อย"))
    body += "  repeatable: 1\n  alreadyCompletedMessage: \"\"\n  conditions: []\n"
    body += "  actions:" + actions([(SET, "opened_toy_chest", 0, None),
                                    (HISTORY, "", 0, "Opened the toy chest in Room03")])
    lib.write("Assets/Data/Interactions/ToyChest_R3_Data.asset", "ToyChest_R3_Data", lib.INTERACTION_SCRIPT, body)

    body = "  interactionId: finish_lullaby\n  displayName: %s\n  interactionMessage: %s\n  failureMessage: %s\n" % (
        q("กล่องดนตรีเก่า (Music Box)"),
        q("คุณไขลานอีกครั้ง เพลงเริ่มใหม่ และเมื่อถึงท่อนที่เคยสะดุด สเตลร้องต่อเสียงสั่นๆ:\n"
          "'หลับเถิดนะ พรุ่งนี้ใครสักคนจะกลับมา'\n"
          "เพลงเล่นจนจบเพลง เปลวเทียนสีฟ้ากลับเป็นสีส้มทีละเล่ม เสียงกระซิบเบาๆ ดังข้างหู: 'ขอบคุณนะ... ฝันดี'\n"
          "จากฝั่งขวาบนของห้อง มีเสียงสลักประตูดังคลิก"),
        q("เพลงเล่นมาถึงท่อนเดิมแล้วก็สะดุดอีก เหมือนยังขาดใครสักคนที่ร้องท่อนสุดท้ายได้"))
    body += "  repeatable: 0\n  alreadyCompletedMessage: %s\n" % q(
        "กล่องดนตรีบรรเลงเพลงกล่อมเด็กแผ่วๆ ตุ๊กตานักบัลเล่ต์หมุนช้าลงเรื่อยๆ ราวกับกำลังจะหลับ")
    body += "  conditions:" + rules([(HAS, "stelle_sang_verse", 0), (HAS_ITEM, "winding_key", 0)])
    body += "  actions:" + actions([(SET, "lullaby_finished", 0, None), (SET, "room03_door_unlocked", 0, None),
                                    (CHANGE_GOAL, "chapter01_complete", 0, None),
                                    (HISTORY, "", 0, "The lullaby played to the end; the Room03 ghost calmed")])
    body += "  successClip: {fileID: 8300000, guid: %s, type: 3}\n  successClipVolume: 0.14\n" % FULL_CLIP
    lib.write("Assets/Data/Interactions/MusicBoxFinish_R3_Data.asset", "MusicBoxFinish_R3_Data",
              lib.INTERACTION_SCRIPT, body)


def block(action_type, target):
    return ('  - type: %d\n    targetId: "%s"\n    secondaryId: ""\n    amount: 0\n    text: ""\n' % (action_type, target))


def edit_interactions():
    path = "Assets/Data/Interactions/MusicBoxWind_R3_Data.asset"
    t = read(path)
    t = replace_once(t, block(3, "winding_key"), "")
    t = replace_once(t, block(0, "room03_door_unlocked"), block(0, "lullaby_stalled"))
    t = replace_once(t, block(6, "chapter01_complete"), "")
    t = re.sub(r'(?m)^  interactionMessage: .*$', lambda m: "  interactionMessage: " + q(
        "คุณเสียบที่ไขลานแล้วหมุนช้าๆ... กริ๊ก กริ๊ก\nเพลงกล่อมเด็กแผ่วๆ ดังขึ้น ตุ๊กตานักบัลเล่ต์เริ่มหมุน เปลวเทียนสีฟ้าเริ่มอุ่นเป็นสีส้ม\n"
        "แต่พอถึงกลางท่อน เพลงก็สะดุดหยุดกึก เทียนกลับเป็นสีฟ้าเหมือนเดิม\nเหมือนมีใครยังรอฟังท่อนที่เหลืออยู่"), t, count=1)
    t = re.sub(r'(?m)^  alreadyCompletedMessage: .*$', lambda m: "  alreadyCompletedMessage: " + q(
        "กล่องดนตรีเงียบอยู่ เพลงสะดุดหยุดกลางท่อนทุกครั้ง"), t, count=1)
    t = replace_once(t, "guid: %s, type: 3}" % FULL_CLIP, "guid: %s, type: 3}" % STALLED_CLIP)
    save(path, t)

    path = "Assets/Data/Interactions/GirlPortrait_R3_Data.asset"
    t = read(path)
    t = replace_once(t, "'ลิลี่ — ผู้ไม่ยอมหลับถ้าไม่มีเพลง'", "'ลิลี่ เวลส์ 1944–1951 — ผู้ไม่ยอมหลับถ้าไม่มีเพลง'")
    save(path, t)

    for name, fear in (("Room03_Quarrel", (-15, -30, 15, -20)), ("Stelle_Scare", (-10, 5, 10))):
        path = "Assets/Data/Dialogue/%s.asset" % name
        t = read(path)
        parts = re.split(r"(?m)^(?=  - optionText: )", t)
        assert len(parts) - 1 == len(fear), (name, len(parts))
        for i, amount in enumerate(fear):
            parts[i + 1] = replace_once(parts[i + 1], "    actions:\n", "    actions:\n" + emotion_action(amount, "    "))
        save(path, "".join(parts))


def edit_room():
    path = "Assets/Resources/Knowledge/Rooms/Room03.asset"
    t = read(path)
    assert "torn_lullaby" not in t, "already applied"
    t = replace_once(t, 'changedBackgroundFlag: "ghost_lullaby_played"', 'changedBackgroundFlag: "lullaby_finished"')
    t = replace_once(t, '  - "winding key"\n', '  - "winding key"\n' + "".join("  - %s\n" % q(w) for w in (
        "หีบของเล่น", "โน้ตเพลง", "toy chest", "sheet music")))
    t = replace_once(t, "ป้ายใต้ภาพเขียนว่า 'ลิลี่ — ผู้ไม่ยอมหลับถ้าไม่มีเพลง'\"",
                     "ป้ายใต้ภาพเขียนว่า 'ลิลี่ เวลส์ 1944–1951 — ผู้ไม่ยอมหลับถ้าไม่มีเพลง'\"")
    for flag, title in (("inspected_girl_portrait", "ภาพวาดเด็กหญิงในกรอบทอง"), ("inspected_clock_r3", "นาฬิกาตั้งพื้นที่หยุดเดิน")):
        t = replace_once(t, '      targetId: "%s"\n      secondaryId: ""\n      amount: 0\n    isPuzzleAnswer: 0\n' % flag,
                         '      targetId: "%s"\n      secondaryId: ""\n      amount: 0\n    isPuzzleAnswer: 0\n'
                         '    canShareAsEvidence: 1\n    evidenceTitle: "%s"\n    carryAcrossRooms: 1\n' % (flag, title))
    t = replace_once(t, '"เมื่อไขลานกล่องดนตรี เพลงกล่อมเด็กก็ดังขึ้นแผ่วๆ และยังบรรเลงต่อไม่หยุด เปลวเทียนกลับเป็นสีส้ม และประตูทางออกปลดล็อกแล้ว"\n'
                        '    revealedWhen:\n    - type: 0\n      targetId: "ghost_lullaby_played"',
                     '"เมื่อสเตลร้องท่อนที่หายไป เพลงกล่อมเด็กก็เล่นจนจบเพลงและยังบรรเลงแผ่วๆ ต่อ เปลวเทียนกลับเป็นสีส้ม และประตูทางออกปลดล็อกแล้ว"\n'
                     '    revealedWhen:\n    - type: 0\n      targetId: "lullaby_finished"')
    new_facts = (
        fact("lullaby_stalls", "เพลงจากกล่องดนตรีสะดุดหยุดกลางท่อนทุกครั้ง เทียนกลับเป็นสีฟ้า เหมือนมีคนรอฟังท่อนที่เหลือ",
             "ghost_lullaby_played", "เพลงที่สะดุดกลางท่อน", ["เพลงสะดุด"]) +
        fact("lily_drawing", "ภาพวาดสีเทียนในหีบของเล่น เขียนว่า 'หนูกับพ่อที่ปราสาทพระจันทร์'",
             "opened_toy_chest", "ภาพวาดของลิลี่", ["ภาพวาดสีเทียน", "ภาพวาดของเด็ก"], carry=True) +
        fact("torn_lullaby", "โน้ตเพลงกล่อมเด็กจากหีบของเล่น ท่อนสุดท้ายถูกฉีกหายไป",
             "opened_toy_chest", "โน้ตเพลงที่ฉีกขาด", ["โน้ตเพลง", "เพลงกล่อม"], carry=True))
    t = replace_once(t, "  steps:\n", new_facts + "  steps:\n")

    line_b = (
        step("open_toy_chest", "เปิดหีบของเล่นที่มุมขวาล่าง", "open_toy_chest", [], ["opened_toy_chest"], [
            "เด็กในภาพคงมีของรักของหวงอยู่ที่ไหนสักแห่ง", "มุมห้องมีหีบเล็กๆ ที่ไม่มีใครเปิดมานาน",
            "เพลงสะดุดกลางท่อน ...ที่หีบอาจมีส่วนที่เหลือ", "ลองเปิดหีบของเล่นดู",
            "หีบของเล่นมีโน้ตเพลงที่ฉีกท่อนท้าย"], "B", ["หีบของเล่น", "หีบ", "toy chest"], ["lullaby_stalls"]) +
        step("ask_stelle_verse", "ให้สเตลดูโน้ตเพลงที่ฉีก เพื่อให้เธอร้องท่อนที่หายไป", "",
             ["ghost_lullaby_played", "opened_toy_chest"], ["stelle_sang_verse"], [
                 "มีใครในห้องนี้คุ้นกับเพลงนี้หรือเปล่านะ", "สเตลดูเหมือนจะรู้อะไรเรื่องเพลง",
                 "โน้ตเพลงที่ฉีกกับคนที่จำเพลงได้ น่าจะต่อกันได้", "ให้สเตลดูโน้ตเพลง แต่ต้องทำให้เธอใจเย็นก่อน",
                 "เอาโน้ตเพลงให้สเตลดูหลังปลอบเธอ หรือสนิทกับเธอก่อน เธอจะร้องท่อนที่หายไป"],
             "B", ["สเตล", "ร้อง", "เพลง", "Stelle"], ["torn_lullaby", "lullaby_stalls"]) +
        step("finish_lullaby", "ไขลานกล่องดนตรีอีกครั้งให้เพลงเล่นจนจบ", "finish_lullaby",
             ["stelle_sang_verse"], ["lullaby_finished"], [
                 "ตอนนี้เพลงน่าจะครบแล้วนะ", "กลับไปที่กล่องดนตรีอีกที",
                 "สเตลร้องท่อนที่หายไปได้แล้ว ลองให้กล่องดนตรีเล่นอีกครั้ง", "ไขลานกล่องดนตรีอีกครั้ง",
                 "ไขลานกล่องดนตรีอีกครั้ง สเตลจะร้องต่อจนจบเพลง"], "B", ["กล่องดนตรี", "music box"]))
    # finish_lullaby also needs the winding key (kept since the first wind)
    line_b = line_b.replace(
        "    availableWhen:\n    - type: 0\n      targetId: stelle_sang_verse\n      amount: 0\n",
        "    availableWhen:\n    - type: 0\n      targetId: stelle_sang_verse\n      amount: 0\n"
        "    - type: %d\n      targetId: winding_key\n      amount: 0\n" % HAS_ITEM, 1)
    t = replace_once(t, '  - stepId: "open_exit"\n', line_b + '  - stepId: "open_exit"\n')
    save(path, t)


def stalled_note(text):
    return ('  - when:\n    - type: 0\n      targetId: "ghost_lullaby_played"\n      secondaryId: ""\n      amount: 0\n'
            '    - type: 1\n      targetId: "lullaby_finished"\n      secondaryId: ""\n      amount: 0\n'
            '    note: %s\n' % q(text))


def edit_npcs():
    notes = {
        "Alice": "เพลงจากกล่องดนตรีสะดุดหยุดกลางท่อน เทียนกลับเป็นสีฟ้า อลิซขนลุกแต่ทำเป็นนิ่ง และคิดว่าคงมีใครรอฟังท่อนที่เหลือ",
        "Rina": "เพลงจากกล่องดนตรีสะดุดหยุดกลางท่อน เทียนกลับเป็นสีฟ้า รินะคิดว่าเพลงยังไม่ครบ และสงสัยว่าใครในห้องจำท่อนที่เหลือได้",
        "Stelle": "เพลงจากกล่องดนตรีสะดุดหยุดกลางท่อน สเตลตกใจเพราะเป็นเพลงที่เธอคุ้นหู แต่ยังกลัวเกินกว่าจะพูดออกมาเอง",
    }
    for npc, note in notes.items():
        path = "Assets/Resources/Knowledge/Npcs/%s.asset" % npc
        t = read(path)
        # "ghost calmed / still playing" now means the song played to the end
        t = t.replace('targetId: "ghost_lullaby_played"', 'targetId: "lullaby_finished"')
        t = replace_once(t, "  situationalNotes:\n", "  situationalNotes:\n" + stalled_note(note))
        if npc == "Stelle":
            t = replace_once(t, '    - type: 4\n      targetId: "Stelle"\n      secondaryId: ""\n      amount: 55\n'
                                '    statement: "สเตลรู้จักเพลงกล่อมเด็ก',
                             '    - type: 0\n      targetId: "stelle_sang_verse"\n      secondaryId: ""\n      amount: 0\n'
                             '    statement: "สเตลรู้จักเพลงกล่อมเด็ก')
            sang = ('    actions:\n    - type: 0\n      targetId: stelle_sang_verse\n      amount: 0\n'
                    '    - type: 7\n      targetId: Stelle\n      amount: 0\n      text: %s\n'
                    % q("สเตลร้องท่อนสุดท้ายของเพลงกล่อมเด็กที่แม่เคยร้องให้ฟัง ให้ผู้เล่นฟัง"))
            reply = q("[Stelle:cry] ...เพลงนี้ แม่เคยร้องให้สเตลฟังค่ะ ท่อนที่หายไปคือ 'หลับเถิดนะ พรุ่งนี้ใครสักคนจะกลับมา' "
                      "...ถ้าไขลานอีกที สเตลจะร้องต่อให้เองค่ะ")
            repeat = q("สเตลจำท่อนนั้นได้แล้วค่ะ ไปไขลานกล่องดนตรีอีกทีนะคะ สเตลจะร้องตามค่ะ")
            reactions = (
                "  - factId: torn_lullaby\n    when:\n"
                '    - type: %d\n      targetId: Stelle\n      secondaryId: fear\n      amount: 50\n'
                "    reply: %s\n    repeatReply: %s\n    relationshipDelta: 3\n%s"
                "  - factId: torn_lullaby\n    when:\n"
                '    - type: %d\n      targetId: Stelle\n      amount: 55\n'
                "    reply: %s\n    repeatReply: %s\n    relationshipDelta: 3\n%s"
                "  - factId: torn_lullaby\n    when: []\n    reply: %s\n    repeatReply: %s\n    relationshipDelta: 0\n"
            ) % (EMOTION_AT_MOST, reply, repeat, sang, REL_AT_LEAST, reply, repeat, sang,
                 q("[Stelle:cry] ฮะ...เพลงนี้... ไม่เอาค่ะ สเตลกลัวเกินกว่าจะร้องตอนนี้ ขอสเตลใจเย็นก่อนนะคะ"),
                 q("[Stelle:cry] ขอโทษค่ะ... สเตลยังกลัวอยู่เลย"))
            if "  evidenceReactions: []\n" in t:
                t = replace_once(t, "  evidenceReactions: []\n", "  evidenceReactions:\n" + reactions)
            elif "  evidenceReactions:\n" in t:
                t = replace_once(t, "  evidenceReactions:\n", "  evidenceReactions:\n" + reactions)
            else:
                t = replace_once(t, "  givesHints:", "  evidenceReactions:\n" + reactions + "  givesHints:")
            caps = "  emotionHintCaps:\n  - emotionId: fear\n    above: 70\n    maxTier: 0\n"
            t = replace_once(t, "  givesHints:", caps + "  givesHints:")
        save(path, t)


def edit_scene():
    s = scenelib.Scene(os.path.join(lib.ROOT, "Assets/Scenes/Room03.unity"))
    box = s.gameobject_by_name("MusicBox")
    for c in s.components(box):
        d = s.get(c)
        if "followUpInteraction:" in d:
            d = re.sub(r"(  followUpInteraction: \{[^}]*\}\n)",
                       lambda m: m.group(1) + "  followUpWhenFlag: \n  finalInteraction: %s\n" % lib.ref("MusicBoxFinish_R3_Data"),
                       d, count=1)
            s.set(c, d)
            break
    else:
        raise AssertionError("music box has no follow-up")
    portrait = s.gameobject_by_name("GirlPortrait")
    parent = int(re.search(r"m_Father: \{fileID: (\d+)\}", s.get(s.transform_of(portrait))).group(1))
    go, _ = s.new_gameobject("ToyChest", parent, 6.111, -3.269)
    s.add_box(go, 1.9, 1.7, trigger=True)
    s.add_script(go, "ObjectInteraction", "  interactionData: %s\n  followUpInteraction: {fileID: 0}\n"
                 "  followUpWhenFlag: \n  finalInteraction: {fileID: 0}\n" % lib.ref("ToyChest_R3_Data"))
    stelle = s.gameobject_by_name("Stelle")
    s.add_script(stelle, "NpcNeedController", "  npcId: Stelle\n  needs: []\n  emotions:\n"
                 "  - emotionId: fear\n    initialValue: 60\n    changePerMinute: -3\n")
    s.save()


if __name__ == "__main__":
    create()
    edit_interactions()
    edit_room()
    edit_npcs()
    edit_scene()
