# แผนลงมือเขียนโค้ด: เนื้อเรื่องใหม่ + คำใบ้ตามบริบท + Token + สีหน้า

ร่าง 25 พ.ย. 2569 · ฐาน `main` @ `dc6f9b5` · เนื้อหาทั้งหมดอยู่ใน [STORY_BIBLE_TH.md](STORY_BIBLE_TH.md)

เอกสารนี้เขียนให้คนหรือ AI ที่เขียนโค้ดต่อทำตามทีละเฟสได้โดยไม่พังของเดิม แต่ละเฟสมี "ไฟล์ที่แตะ / สิ่งที่ต้องทำ / เทสต์ที่ต้องเพิ่ม / ประตูผ่านเฟส" **ห้ามข้ามประตูผ่านเฟส**

---

## 0. กฎเหล็ก (อ่านก่อนเริ่มทุกครั้ง)

1. **ทำงานจาก `main` เท่านั้น** checkout `C:\Bismarck\AI_MysteryGame` ยังอยู่ `codex/room01-companion` ซึ่งตามหลัง main 38 commit ให้สร้าง branch ใหม่ `codex/story-v2` จาก `main` (หรือใช้ worktree) ห้าม reset/clean ไฟล์ที่ไม่ได้ track ของผู้ใช้
2. **Engine ก่อน เนื้อหาทีหลัง** เฟส 1–3 เพิ่มความสามารถโดย **ไม่แก้ asset เนื้อหาเกมหลักเลย** เทสต์เดิมทั้งหมดต้องผ่านเหมือนเดิม เฟส 4–7 เปลี่ยนเนื้อหา **ทีละห้อง** และแก้เทสต์ที่ผูกกับเนื้อหาห้องนั้นใน commit เดียวกัน
3. **enum ที่ Unity serialize ต่อท้ายเท่านั้น** (`ConditionType`, `ActionType`, `HintLevel`, `MiniEventTriggerType`, `CompanionInteractionOperation`) Unity เก็บเป็นเลขลำดับ แทรกกลางทำให้ asset ทุกไฟล์ความหมายเพี้ยนเงียบๆ
4. **ห้ามเปลี่ยนชื่อ id เดิม** (flag, factId, stepId, interactionId, itemId, npcId) และห้ามเปลี่ยนรหัส `4592` / คำตอบ "พรุ่งนี้" — `found_note` มี 101 จุดในเทสต์, `4592` มี 67 จุด, `note_direction` 51 จุด
5. **ฟิลด์ใหม่ใน ScriptableObject/สถานะเซฟต้องมีค่าเริ่มต้นที่ทำงานเหมือนเดิม** (list ว่าง, false, 0) asset เก่าที่ไม่มีฟิลด์ต้องโหลดได้ เซฟ `SaveSystem.Version` คง 1 เพิ่มได้เฉพาะ field แบบเสริม
6. **AI ไม่ตัดสินอะไรเอง** AI เลือกได้เฉพาะจากรายการปิดที่ engine ส่งให้ (hint step id, emotion, gesture) แล้ว engine ตรวจซ้ำก่อนใช้ เนื้อคำใบ้มาจาก asset เท่านั้น ตาม `NpcReplyPolicy.HintStyleContract`
7. **ทุกเฟสจบด้วย**: EditMode + PlayMode ผ่านครบ, `ContentValidator` ไม่มี error ทั้ง main และ Sample (Observatory), compile ไม่มี warning ใหม่ แล้วจึง commit ถ้ารอบไหนมี failure ห้ามรายงานว่าผ่าน
8. ข้อความในเกมเป็นภาษาไทย คำใบ้ห้ามพูดถึงปุ่ม/คีย์บอร์ด (`NpcReplyPolicy.MentionsGameControls` จะจับ)
9. **เบาะแสที่อ้างถึงภาพต้องตรงกับภาพจริง** ก่อนเขียนเนื้อหาห้องใด ให้ crop ภาพพื้นหลังดูจุดนั้น (จำนวน รอย เวลา สี) ภาพ Room01 ปรับแล้ว: รอยขีด 7 เส้น นาฬิกาแขวน 03:00 (`tools/art/room01.py`)
10. สคริปต์ภาพต้องใช้ `pillow numpy scipy` เทียบภาพด้วย RGB ทีละพิกเซล (numpy) **ห้ามใช้ `ImageChops.difference(...).getbbox()` กับภาพ RGBA** เพราะดูแค่ช่อง alpha จึงบอกว่า "ไม่ต่าง" เสมอ

### คำสั่งรันเทสต์ (PowerShell)

```powershell
& 'C:/Program Files/Unity/Hub/Editor/2021.3.16f1/Editor/Unity.exe' -batchmode -nographics -projectPath "C:/Bismarck/AI_MysteryGame" -runTests -testPlatform EditMode -testResults "C:/Bismarck/AI_MysteryGame/Logs/StoryV2/EditMode.xml" -logFile "C:/Bismarck/AI_MysteryGame/Logs/StoryV2/EditMode.log"
```

```powershell
& 'C:/Program Files/Unity/Hub/Editor/2021.3.16f1/Editor/Unity.exe' -batchmode -nographics -projectPath "C:/Bismarck/AI_MysteryGame" -runTests -testPlatform PlayMode -testResults "C:/Bismarck/AI_MysteryGame/Logs/StoryV2/PlayMode.xml" -logFile "C:/Bismarck/AI_MysteryGame/Logs/StoryV2/PlayMode.log"
```

ปิด Unity Editor ก่อนรัน batchmode (โปรเจกต์เปิดซ้อนไม่ได้) ถ้ารันใน worktree ให้เปลี่ยน `-projectPath`

### ขั้นตอนเริ่มต้น (เฟส 0)

1. `git fetch` แล้ว `git switch -c codex/story-v2 main` (หรือ worktree)
2. รันเทสต์ทั้งสองชุด บันทึก baseline (จำนวนผ่าน, SHA) ลง `docs/verification/STORY_V2_BASELINE.json`
3. คัดลอก `docs/STORY_BIBLE_TH.md` และไฟล์นี้เข้า branch (ตอนนี้เป็นไฟล์ที่ไม่ได้ track ใน checkout เก่า)
4. **ประตูผ่าน**: baseline ผ่าน 100%

---

## 1. ภาพรวมสถาปัตยกรรมที่เพิ่ม

```
GameState (ความจริง)
 ├─ flags / items / relationship / npc emotion+need      (มีแล้ว)
 ├─ counters  ← ใหม่: attempts.<interactionId>, hint.<stepId>.tier, hint_tokens, loop.count
 └─ journal                                               (มีแล้ว)

HintEngine (ใหม่, Knowledge/)
 ├─ HintFrontier      : ขั้นที่เปิดอยู่ทั้งหมดของห้อง (ไม่ใช่แค่ขั้นแรก)
 ├─ HintTargetSelector: ให้คะแนนแต่ละขั้นจากบริบท → เลือก 1 ขั้น (deterministic)
 ├─ HintTierPolicy    : เพดานจากความชอบ + อารมณ์ NPC, ราคา token, ส่วนลด
 └─ HintRequest/Result: ข้อมูลที่ UI, AI และ journal ใช้ร่วมกัน

CaseFile (ใหม่)       : หลักฐาน carryAcrossRooms ใช้ข้ามห้องได้
Deduction (ใหม่)      : กระดานสรุปความจริง Room04 + ตอนจบ
TokenWallet + HintShop (ใหม่): ยอด token, ร้านจำลอง, รายได้จากการเล่น
NpcExpression (ใหม่, เฟส 8): สีหน้า/ท่าทางทันทีและจาก AI
```

ของเดิมที่ **ต้องคงพฤติกรรม**: `NpcKnowledgeContextBuilder.Build`, `context.CurrentStep`, `HintReply`, `TryGroundHint`, การขอคำใบ้ด้วยการพิมพ์ (`IsAskingForHint`) — เส้นทางเดิมยังใช้ได้และฟรี (ขั้น 0–1 ตามเพดานเดิม) ระบบ token เป็นเส้นทางใหม่ผ่านปุ่ม

---

## 2. เฟส 1 — Engine คำใบ้หลายขั้นตามบริบท (ไม่แตะเนื้อหา)

### 2.1 ข้อมูล: `Assets/Scripts/Knowledge/RoomKnowledgeData.cs`

เพิ่มใน `PuzzleStep` (ต่อท้ายฟิลด์เดิม):

```csharp
[TextArea(2, 4)] public string nudgeHint;     // tier 0
[TextArea(2, 4)] public string solutionHint;  // tier 4 (เฉลยขั้นนี้)
public string branchId;                       // "A", "B" ... ว่างได้
public bool critical = true;                  // false = ขั้นเสริม ไม่บังคับผ่านห้อง
public List<string> topicTerms = new List<string>();      // คำที่ผู้เล่นใช้เรียกเรื่องนี้
public List<string> requiredEvidence = new List<string>(); // factId ที่ต้องเชื่อม
```

เพิ่มใน `RoomFact`: `public bool carryAcrossRooms;`

**ห้ามแก้ `HintLevel`** เพิ่ม enum ใหม่แยก (ไฟล์เดียวกัน):

```csharp
public enum HintTier { Nudge = 0, Direction = 1, Link = 2, Method = 3, Solution = 4 }
```

เพิ่มเมธอดใน `PuzzleStep`:

```csharp
public string HintForTier(HintTier tier)
// Nudge → Pick(nudgeHint, vagueHint)
// Direction → Pick(vagueHint)
// Link → Pick(normalHint, vagueHint)
// Method → Pick(explicitHint, normalHint, vagueHint)
// Solution → Pick(solutionHint, explicitHint, normalHint, vagueHint)
public static HintLevel ToLegacyLevel(HintTier tier)  // Nudge/Direction→Vague, Link→Normal, Method/Solution→Explicit
```

`HintFor(HintLevel)` เดิมห้ามเปลี่ยน

### 2.2 สถานะ: counters ใน `GameState` + `StateSnapshot`

- `StateSnapshot`: เพิ่ม `public List<CounterSnapshot> Counters = new List<CounterSnapshot>();` และคลาส `[Serializable] CounterSnapshot { string Id; int Value; }`
- `GameState`: `int GetCounter(string id)`, `void SetCounter(string id, int v)`, `void AddCounter(string id, int delta)` (clamp ≥ 0), รวมใน `CreateSnapshot` / `TryRestoreSnapshot` / `ResetState`
- `SnapshotValidator.TryNormalize`: Id ไม่ว่าง, Value ≥ 0 และ ≤ 1,000,000, ไม่ซ้ำ
- id มาตรฐาน (ทำเป็น const ใน `Assets/Scripts/Core/CounterIds.cs`): `attempts.<interactionId>`, `hint.<roomId>.<stepId>.tier` (ขั้นสูงสุดที่เคยให้ +1, 0 = ยังไม่เคย), `hint_tokens`, `loop.count`, `room_seconds.<roomId>`
- นับการลองผิด: ใน `InteractionSystem` ตรงที่ `TryExecute` คืน false เพราะ `inputPuzzle.TrySolve` ไม่ผ่าน → `AddCounter("attempts." + data.interactionId, 1)` (มี event `InteractionSystem.Completed(data, success)` อยู่แล้ว ใช้ได้) keypad ที่ใส่ผิดเรียก `TryExecute` ด้วยคำตอบผิดอยู่แล้วจึงนับได้ทันที
- เวลาที่อยู่ในห้อง: `RoomTransitionManager` หรือ component เล็กใหม่บวก `room_seconds.<roomId>` ทุก 5 วินาที (ไม่บวกตอนเปิด modal)

### 2.3 ตัวเลือกขั้น: `Assets/Scripts/Knowledge/HintTargetSelector.cs` (ใหม่)

```csharp
public sealed class HintCandidate { public PuzzleStep Step; public int Score; public List<string> Reasons; }
public static class HintTargetSelector
{
    public static List<PuzzleStep> OpenSteps(RoomKnowledgeData room, GameState state);
    // ทุกขั้นที่ IsAvailable && !IsCompleted เรียงตามลำดับใน asset
    public static List<HintCandidate> Rank(RoomKnowledgeData room, GameState state, string message);
    public static PuzzleStep Choose(RoomKnowledgeData room, GameState state, string message);
}
```

กติกาคะแนน (ค่าคงที่ใน `HintScoring` เพื่อปรับและเทสต์ง่าย):

| เงื่อนไข | คะแนน | reason id |
| --- | --- | --- |
| ข้อความผู้เล่นมีคำใน `topicTerms` ของขั้น | +40 | `topic` |
| มีหลักฐานใน `requiredEvidence` ครบทุกชิ้น (revealed) | +25 | `evidence_ready` |
| มีบางชิ้น | +10 | `evidence_partial` |
| `attempts.<interactionId>` ≥ 1 | +8 ต่อครั้ง สูงสุด +24 | `failed_attempts` |
| `critical == true` | +10 | `critical` |
| เคยใบ้ขั้นนี้แล้ว | +5 | `continuing` (ช่วยให้ใบ้ต่อเนื่องแทนกระโดดไปมา) |
| ลำดับใน asset | −1 ต่อตำแหน่ง | `order` (ตัดสินเสมอ) |

`Choose` คืนอันดับ 1 (ถ้าเสมอใช้ลำดับ asset) คืน null เมื่อไม่มีขั้นเปิด เหตุผล (`Reasons`) ใช้แสดงใน debug overlay และรายงานผล ห้ามส่งให้ผู้เล่นตรงๆ

### 2.4 นโยบายขั้นและราคา: `Assets/Scripts/Knowledge/HintTierPolicy.cs` (ใหม่)

```csharp
public struct HintOffer { public HintTier MaxTier; public int[] CostByTier; public string BlockedReason; }
public static HintOffer Offer(NpcProfileData npc, GameState state, PuzzleStep step);
```

- เพดานจากความชอบ (ค่าใน `GameDefinition` เพิ่มฟิลด์ `hintTierThresholds = {0, 30, 45, 60, 75}` = ความชอบขั้นต่ำของ tier 0..4)
- ตัดด้วย `RelationshipTone.maxHintLevel` เดิม (แปลง: None → ห้ามทุก tier, Vague → ≤ Direction, Normal → ≤ Link, Explicit → ≤ Solution)
- ตัดด้วยอารมณ์ (ข้อมูลใน `NpcProfileData` ใหม่ `List<EmotionHintCap> emotionHintCaps { string emotionId; float above; HintTier maxTier; }` เช่น Stelle `fear > 70 → Nudge`) อ่านจาก `GameState.GetNpcEmotion`
- `givesHints == false` → `BlockedReason = "refuses"` ไม่มี tier ใด (Sena)
- ราคา: `GameDefinition.hintTierCosts = {0, 1, 2, 3, 5}` ส่วนลด 1 token เมื่อความชอบ ≥ `hintDiscountRelationship` (75) ราคาไม่ต่ำกว่า 0
- ขั้นที่เคยซื้อแล้ว (`hint.<room>.<step>.tier` ≥ tier+1) ราคา 0 (อ่านซ้ำฟรี)
- เทียร์ที่ขอต้อง ≤ เพดาน และ ≥ 0 ไม่งั้นปฏิเสธ (ไม่หักเงิน)

### 2.5 ต่อกับ context เดิม: `NpcKnowledgeContext` + `NpcKnowledgeContextBuilder`

- เพิ่มฟิลด์ใน context: `List<PuzzleStep> OpenSteps`, `PuzzleStep HintTarget`, `HintTier? RequestedTier`, `List<string> HintReasons`, `List<RoomFact> CaseFacts`
- เพิ่ม overload `Build(npcId, roomId, state, playerAskedForHint, HintRequest request)` โดย `Build` เดิมเรียก overload นี้ด้วย `request = null` → **พฤติกรรมเดิมทุกอย่าง** (`CurrentStep`, `AllowedHintLevel`, `DeterministicHint`) ไม่เปลี่ยน
- เมื่อ `request != null`: `HintTarget = HintTargetSelector.Choose(...)`, `DeterministicHint = HintTarget.HintForTier(request.Tier)`, `AllowedHintLevel = ToLegacyLevel(request.Tier)` เพื่อให้ `TryGroundHint` และ `ResponseInsights` เดิมใช้ได้
- `NpcReplyPolicy.HintReply` ใช้ `HintTarget ?? CurrentStep` ในการสร้าง `hintId` รูปแบบใหม่ `hint.<room>.<step>.<npc>.T<tier>` เฉพาะเส้นทาง request (เส้นทางเดิมคงรูปแบบเดิม เพราะ journal และเทสต์อ่านอยู่)
- ส่วน prompt คำใบ้ใน `AiDialogueGenerator.BuildReplyPrompt` เพิ่มบรรทัดบริบท (ไม่ใส่เนื้อคำใบ้ระดับอื่น): สิ่งที่ผู้เล่นมีอยู่ (ชื่อหลักฐานเท่านั้น), จำนวนครั้งที่ลองผิด, อารมณ์ NPC ตอนนี้, ระดับที่ซื้อ — ให้ AI ปรับน้ำเสียง (เช่น "ลองหลายครั้งแล้วนะ ใจเย็นๆ") ข้อความเหล่านี้ห้ามมีเนื้อคำใบ้

### 2.6 เทสต์ที่ต้องเพิ่ม (EditMode, ใช้ `ScriptableObject.CreateInstance` สร้างห้องจำลองในเทสต์ ไม่ใช้ asset จริง)

ไฟล์ `Assets/Tests/Editor/HintEngineTests.cs` (สืบทอด `GameStateFixture`):
1. `OpenStepsIncludesParallelBranches` — ห้องจำลองสองสาย ทั้งสองเปิดพร้อมกัน
2. `TopicMentionWinsOverOrder` — ข้อความพูดถึง topic ของสาย B → เลือก B
3. `ReadyEvidencePrefersLinkStep` — มีหลักฐานครบ → เลือกขั้นนั้น
4. `FailedAttemptsRaisePriority` — ลองผิด 3 ครั้ง → เลือกขั้นนั้น
5. `TierCapByRelationshipAndTone` — ความชอบ 30 → เพดาน Direction; tone Normal ตัดเหลือ Link
6. `EmotionCapOverridesRelationship` — fear 80 → Nudge แม้ความชอบ 90
7. `GatekeeperBlocksAllTiers` — `givesHints=false`
8. `RepurchaseIsFree` และ `CostDiscountAtHighRelationship`
9. `TierFallbackPicksLowerAuthoredText` — `solutionHint` ว่าง → ใช้ explicit
10. `LegacyBuildUnchanged` — `Build(..., request:null)` ให้ `CurrentStep`/`DeterministicHint` เท่าเดิมกับ Room01 จริง
11. `CountersSurviveSnapshotAndRejectNegative` + `OldSaveWithoutCountersLoads` (JSON เก่าไม่มี field `Counters`)
12. `WrongKeypadAnswerIncrementsAttempts`

**ประตูผ่านเฟส 1**: เทสต์เดิมผ่านครบ + เทสต์ใหม่ผ่าน + ไม่มี asset เนื้อหาใน diff (`git diff --stat -- Assets/Data Assets/Resources Assets/Scenes` ต้องว่าง)

---

## 3. เฟส 2 — Case file, หลักฐานที่มีผล, กระดานสรุป (engine)

### 3.1 Case file: `Assets/Scripts/Knowledge/CaseFile.cs` (ใหม่)

```csharp
public static class CaseFile
{
    public static List<(RoomKnowledgeData room, RoomFact fact)> Revealed(GameState state);
    // ทุกห้องใน GameDefinition.rooms: fact.carryAcrossRooms && fact.IsRevealed(state)
    public static bool Has(GameState state, string factId);
}
```

ระวัง: `RoomFact.IsRevealed` ประเมิน condition ด้วย flag ซึ่งเป็น global อยู่แล้ว จึงใช้ข้ามห้องได้ ไม่ต้องย้ายข้อมูล

- `EvidenceSharing.Available`: เพิ่ม fact จาก `CaseFile` ของห้องอื่น ต่อท้ายรายการเดิม (ห้องปัจจุบันมาก่อน ลำดับเดิมไม่เปลี่ยน)
- `EvidenceSharing.TryShare`: ถ้าไม่เจอ fact ในห้องปัจจุบัน ให้ค้นใน CaseFile และใช้ **roomId ของห้องเจ้าของ fact** ใน `SharedFlag` (ไม่ใช่ห้องปัจจุบัน) เพื่อไม่ให้รางวัลซ้ำเมื่อยื่นในห้องอื่น
- `NpcProfileData.KnowsFact`: เดิมดู `EvidenceSharing.HasBeenShared` กับห้องปัจจุบันเท่านั้น → ให้ลองห้องเจ้าของ fact ด้วย
- `NpcKnowledgeContextBuilder.SplitFacts`: เพิ่ม case fact จากห้องอื่นที่ NPC รู้ (ถูกยื่นแล้ว หรืออยู่ใน `knownFactIds`) เข้า `KnownFacts`
- `RoomFact.factId` ต้องไม่ซ้ำทั้งเกม (`ContentValidator` ตรวจอยู่แล้ว ✔)
- ตั้ง `carryAcrossRooms` ใน asset **ยังไม่ทำ** (เป็นงานเฟสเนื้อหา)

### 3.2 หลักฐานที่สั่งผลได้: `EvidenceReaction`

เพิ่ม `public List<ActionCommand> actions = new List<ActionCommand>();` และ `public List<ConditionRule> unlockWhen` ไม่ต้อง (ใช้ `when` เดิม) ทำงานเฉพาะครั้งแรก (`!repeated`) หลังให้ความสัมพันธ์ ใช้ตั้ง flag เช่น `stelle_sang_verse` หรือปลดความลับ ห้ามใช้ `AddItem` ที่เป็นของสำคัญโดยไม่มีทางอื่นได้ (ContentValidator เตือน)

### 3.3 ConditionType ใหม่ (ต่อท้าย enum)

```
NpcEmotionAtMost = 11, NpcEmotionAtLeast = 12, CounterAtLeast = 13, CaseFactRevealed = 14
```

แก้ `ConditionRule.Evaluate` + `ContentValidator.Rules` (ตรวจ npc id / fact id ที่อ้างถึง) เพิ่มเทสต์ทีละ type

### 3.4 ActionType ใหม่ (ต่อท้าย)

```
AddCounter = 11, GrantHintTokens = 12
```

`GrantHintTokens` ต้องจ่ายครั้งเดียวต่อแหล่ง: ใช้ `targetId` เป็น reward id และตั้ง flag `reward.<id>.granted` ก่อนบวก

### 3.5 กระดานสรุป: `Assets/Scripts/Story/DeductionData.cs` + `DeductionBoardUI.cs` (ใหม่, สร้างโฟลเดอร์ `Story/` เอง บน `main` ยังไม่มี; อยู่ใต้ `MysteryGame.Runtime.asmdef` อัตโนมัติ)

```csharp
[CreateAssetMenu(menuName = "Game/Deduction Data")]
public class DeductionData : ScriptableObject {
  public string deductionId;
  public List<DeductionQuestion> questions;
  public List<DeductionEnding> endings;   // ลำดับสำคัญ: อันแรกที่เงื่อนไขผ่านชนะ
}
[Serializable] public class DeductionQuestion {
  public string questionId; [TextArea] public string prompt;
  public List<DeductionOption> options; public int requiredEvidenceCount = 2;
}
[Serializable] public class DeductionOption {
  public string optionId; public string text; public bool correct;
  public List<string> acceptedEvidence;   // factId, "flag:<id>", "secret:<npc>.<factId>"
  [TextArea] public string wrongFeedback; // ใช้เป็นโน้ตลายมือในตอนจบแบบวน
}
[Serializable] public class DeductionEnding {
  public string endingId; public List<string> requiredCorrect; // questionId
  public List<ConditionRule> conditions; public List<ActionCommand> actions;
  public DialogueData scene; public bool loopsBack; public bool endsGame;
}
```

`DeductionEngine` (static, ไม่มี UI ทดสอบได้):
- `IReadOnlyList<EvidenceRef> AvailableEvidence(state)` = case file + flags ที่ระบุใน acceptedEvidence ของทุก option + ความลับที่ flag `secret.<npc>.<id>.told` ตั้งแล้ว
- `bool Answer(state, questionId, optionId, IList<string> evidence, out bool correct)` ตรวจว่าหลักฐานทุกชิ้นผู้เล่น "มีจริง" และอยู่ใน `acceptedEvidence` ครบ `requiredEvidenceCount` เก็บผลเป็น flag `deduction.<id>.<q>.correct` / `.answered`
- `DeductionEnding Resolve(state, data)` เลือกตอนจบ ทำ actions และ `loopsBack`: `AddCounter("loop.count",1)`, `AddJournalEntry("loop.<n>", "ข้อความในลายมือของผม", wrongFeedback ของข้อที่ผิด)`, ล้าง flag `deduction.*` แล้วโหลด checkpoint ต้น Room04 (ดู 6.4)

UI: IMGUI ผ่าน `ModalGui` แบบเดียวกับ `KeypadLockUI` / `JournalUI` (ถือ `InputGate`, กินคลิก, ปิดด้วย Esc) หน้าจอ: รายการคำถามซ้าย, ตัวเลือกกลาง, ช่องหลักฐาน 2 ช่องขวา (เลือกจากรายการที่มี), ปุ่ม "ยืนยัน" แสดงผลถูก/ผิดทันทีเฉพาะว่ามีหลักฐานพอหรือไม่ **ไม่บอกว่าถูก** จนกด "สรุปความจริง" ที่ตอบครบ 4 ข้อ

### 3.6 เทสต์ (EditMode)

`CaseFileTests`: ยื่นหลักฐานข้ามห้องให้รางวัลครั้งเดียว, ห้องปัจจุบันยังมาก่อน, fact ที่ไม่ carry ไม่ข้ามห้อง, NPC รู้ fact หลังถูกยื่นในห้องอื่น
`EvidenceActionTests`: actions ทำครั้งเดียว, ไม่ทำเมื่อ `when` ไม่ผ่าน
`ConditionTypeTests`: 4 type ใหม่ + validator จับ id ผิด
`DeductionEngineTests`: หลักฐานที่ไม่มีจริงถูกปฏิเสธ, ต้องครบจำนวน, ลำดับตอนจบ, loop เพิ่ม counter + journal, เซฟ/โหลดกลางกระดานไม่เสียคำตอบ

**ประตูผ่านเฟส 2**: เหมือนเฟส 1 และยังไม่มี asset เนื้อหาใน diff

---

## 4. เฟส 3 — Token, ร้านจำลอง, ปุ่มขอคำใบ้

### 4.1 Wallet: `Assets/Scripts/Core/HintWallet.cs` (ใหม่)

- ยอดเก็บใน counter `hint_tokens` (จึงอยู่ในเซฟ atomic เดิม)
- `bool TrySpend(GameState, int amount, string reasonId)`, `void Grant(GameState, int amount, string rewardId)` (กันจ่ายซ้ำด้วย flag)
- `GameDefinition` เพิ่ม `startingHintTokens = 3`
- **เริ่มเกมใหม่** (`ResetState`) ตั้ง token = startingHintTokens

### 4.2 ร้านจำลอง: `Assets/Scripts/UI/HintShopUI.cs` (ใหม่)

- แพ็ก 5 / 15 / 40 token ราคาแสดง 29 / 79 / 179 บาท ป้าย "โหมดทดลอง ไม่มีการตัดเงินจริง" ตลอดเวลา
- กด "ซื้อ" → หน้ายืนยัน → `IHintStore.Purchase(packId, callback)` อินเทอร์เฟซเดียว มี `MockHintStore` (สำเร็จเสมอหลัง 1 วินาที, มีโหมดจำลองล้มเหลวสำหรับเทสต์) ถ้าอาจารย์อยากเห็น Unity IAP ค่อยเพิ่ม `UnityIapHintStore` ใช้ Fake Store ทีหลัง โดยไม่แตะ UI
- รายการซื้อบันทึกใน journal หน้า "ประวัติร้านค้า" (ไม่ใช่ฐานข้อมูลการเงิน)
- **ไม่มี** การเก็บข้อมูลบัตร/อีเมล/เบอร์ใดๆ

รายได้ token จากการเล่น (ตั้งผ่าน `GrantHintTokens` ใน asset เฟสเนื้อหา): จบแต่ละห้อง +2, เปิดความลับ NPC ครั้งแรก +1, หาหลักฐานเสริมครบในห้อง +1 — ผู้เล่นที่ไม่ซื้อต้องจบเกมได้ (เทสต์ 4.4 ข้อ 5)

### 4.3 ปุ่ม "ขอคำใบ้" ในหน้าคุย: `DialogueManager` + `Assets/Scripts/UI/HintRequestPanel.cs` (ใหม่)

ลำดับการทำงาน (ต้องตรงตามนี้):
1. ปุ่ม 💡 ข้างปุ่ม "หลักฐาน" เปิดแผงเลือก tier 0–4 แต่ละแถวแสดงชื่อขั้น ราคา และล็อก (เกินเพดาน: บอกเหตุผลตามบุคลิก เช่น "ยังไม่สนิทพอ") ข้อมูลจาก `HintTierPolicy.Offer`
2. ผู้เล่นเลือก tier → **ยังไม่หักเงิน** สร้าง `HintRequest { npcId, tier, message = "(ขอคำใบ้)", serial }`
3. Build context ด้วย request → ถ้า `HintTarget == null` ตอบ "ทำครบแล้ว" ไม่หักเงิน
4. ส่ง AI แบบเดิม (`chatOperation`/`AiRequestOperation`) prompt คำใบ้ + บริบท 2.5
5. ตอบกลับ → `TryGroundHint` ผ่าน: ใช้ข้อความ AI; ไม่ผ่าน/timeout/ไม่มี AI: ใช้คำใบ้ที่เขียนไว้ตรงๆ (ถือว่าได้คำใบ้แล้ว)
6. **หักเงินตอนนี้** ด้วย `TrySpend` แล้วตั้ง `hint.<room>.<step>.tier` ถ้า serial ไม่ตรง (ปิดบท/เริ่มเกมใหม่/โหลดเซฟระหว่างรอ) → ทิ้งคำตอบและไม่หักเงิน (ใช้กลไก `chatRequestSerial` + `StateReset`/`StateRestored` แบบที่ `NpcEventController` ทำ)
7. บันทึก journal (`AddJournalEntry(hintId, ...)` คืน false ถ้าเคยมี → ไม่ทำซ้ำ) ความสัมพันธ์ไม่เปลี่ยน
8. เงินไม่พอ → ปุ่มเปลี่ยนเป็น "ไปร้านค้า" ไม่ส่ง request

การพิมพ์ขอคำใบ้แบบเดิมยังทำงาน แต่จำกัดที่ tier ≤ Direction และฟรี (ปรับใน `ResolveHintLevel` เฉพาะเมื่อ `GameDefinition.useHintTokens == true` ซึ่งตั้งใน asset เกมหลักเฟส 4 เท่านั้น — Sample/Observatory คงพฤติกรรมเดิม)

### 4.4 เทสต์

EditMode `HintWalletTests`: ใช้จ่ายเกินยอดไม่ได้, รางวัลจ่ายครั้งเดียว, reset คืนยอดเริ่มต้น, เซฟ/โหลดยอดตรง
PlayMode `HintPurchasePlayTests` (provider จำลองแบบ `AiRequestLifecycleTests`):
1. ซื้อสำเร็จ หักตาม tier
2. AI ตอบช้าแล้วผู้เล่นปิดบทคุย → ไม่หัก
3. AI ตอบผิดนโยบาย → ใช้คำใบ้ที่เขียนไว้ หักเงิน 1 ครั้ง
4. ขอ tier เดิมซ้ำ → ราคา 0
5. **จบทุกห้องได้ด้วย token เริ่มต้น + รายได้ในเกม โดยไม่ซื้อ** (เดินขั้นวิกฤตทั้งเกมด้วย helper)
6. เปิด F10/journal ระหว่างรอ → แผงคำใบ้ไม่รับคีย์ (InputGate)

**ประตูผ่านเฟส 3**: เทสต์ทั้งหมดผ่าน + ลองกดใน Editor ด้วยมือ 1 รอบ (บันทึกภาพหน้าจอแผงคำใบ้)

---

## 5. เฟส 4–6 — เนื้อหาทีละห้อง

### 5.1 วิธีสร้าง/แก้ asset ให้ถูก (ใช้ทุกห้อง)

- **asset ScriptableObject ใหม่**: สร้างผ่าน Unity (Create menu) หรือเขียน editor script ใน `Assets/Editor/StoryV2Authoring.cs` ที่สร้างด้วย `ScriptableObject.CreateInstance` + `AssetDatabase.CreateAsset` แล้วรันด้วย `-executeMethod` วิธีนี้ได้ `.meta` และ `m_Script` guid ถูกต้องเสมอ **ห้ามเขียน .asset ใหม่ด้วยมือโดยเดา guid**
- **แก้ asset เดิม**: แก้ข้อความ YAML ตรงได้ แต่ภาษาไทยในไฟล์เดิมมีทั้งแบบตรงและแบบ `\uXXXX` คงรูปแบบเดิมของไฟล์ แล้วเปิด Unity ให้ reimport ก่อนรันเทสต์
- **วัตถุใหม่ในฉาก** (trigger ทับของที่มีในภาพอยู่แล้ว): ใช้ `tools/art/scenelib.py` (`new_gameobject`, `add_box(..., trigger=True)`, `add_script`) ตำแหน่งจากพิกเซล 1920×1080: `world_x = (px − 960) / 108`, `world_y = (540 − py) / 108` กล่องพิกเซลของ prop ได้จาก `*_layout.json` ที่ `room01.py` / `room02.py` / `paint_room03.py` เขียนออกมาเมื่อรัน ใส่ component `ObjectInteraction` ชี้ InteractionData ใหม่ และคัดลอกค่าฟิลด์จาก object เดิมในฉากเดียวกัน (เช่น `Painting`) แล้วรัน `scenelib.validate()`
- หลังเพิ่ม interactable: ตรวจ `InteractionFocus` ไม่ทับกับ trigger เดิมจนกดยาก (ถ้าทับ ระบบเลือกอันใกล้เท้าที่สุด แต่ควรเว้นระยะ)
- ไอเท็มใหม่ (`pocket_watch`) ต้องมี `ItemData` + รูป + เพิ่มใน `GameDefinition.items` ไม่งั้น popup ไม่มีรูป
- คำตอบ/รหัสใหม่ใส่ `protectedTerms` ใน fact ที่ `isPuzzleAnswer=1` เสมอ (`703`, `0301`) validator บังคับ
- keypad รองรับคำตอบตัวเลขเดียว 1–8 หลัก (`ObjectInteraction` ใช้ keypad เฉพาะ `numeric && acceptedAnswers.Count == 1`)

### 5.2 Room01 (เฟส 4)

ทำตาม Story Bible หัวข้อ 4 ลำดับงาน:
1. เพิ่ม facts: `door_chain_plaque`, `door_tally`, `wall_clock_three`, `family_photo`, `floor_papers_1951`, `door_chain_code` (`isPuzzleAnswer=1`, protectedTerms `703`) และตั้ง `carryAcrossRooms` ให้ `painting_arrow`, `door_tally`, `wall_clock_three`, `family_photo`, `floor_papers_1951`
2. InteractionData ใหม่: `inspect_door_chain` (ที่ object `Door` เดิม — ใช้ trigger ใหม่ซ้อนไม่ได้ ให้เป็น object ใหม่ `DoorChain` ด้านข้างประตู), `inspect_tally_marks`, `inspect_wall_clock`, `inspect_sideboard_photo`, `inspect_floor_papers`, `open_door_chain` + `InputPuzzleData` `door_chain_code` (numeric, `703`)
3. `Door_Data` (`unlock_door`): conditions เพิ่ม `HasFlag door_chain_open` ต่อท้าย (คง HasItem key)
4. steps: แทรกขั้นสาย B **ก่อน** `unlock_door` ตั้ง `branchId`, `topicTerms`, `requiredEvidence` ใส่คำใบ้ 5 ขั้นตาม Story Bible และเพิ่ม `nudgeHint`/`solutionHint` ให้ขั้นสาย A เดิม
5. `gameplayTerms` เพิ่ม: โซ่, รอยขีด, นาฬิกาแขวน, รูปถ่าย, กระดาษบนพื้น, chain, tally, clock, photo
6. Alice: ความลับ `alice_brother` ต้องเปิดได้ 2 ทาง แต่ `ConditionRule` เป็น AND ทั้งหมด จึงใช้ flag กลางตัวเดียว `alice_brother_unlocked`:
   - แก้ `alice_brother.when` = `HasFlag alice_brother_unlocked` อย่างเดียว
   - ทาง 1: `evidenceReactions` ของ Alice ต่อ `family_photo` (`when` = ความชอบ ≥ 40) actions `SetFlag alice_brother_unlocked` บทพูดที่เธอเผลอพูดถึงน้อง
   - ทาง 2: mini event ใหม่ `Alice_Brother_Event` (trigger `RoomProgress`, conditions `RelationshipAtLeast Alice 60` + `MissingFlag alice_brother_unlocked`) ตัวเลือกใดก็ตั้ง flag เดียวกัน
   - ไม่เพิ่ม OR ใน `ConditionRule` (ลดความเสี่ยงกับ asset เดิม)
7. Companion scenario: เพิ่ม `searchSpots` ที่ `room01.door` ให้ Alice ค้นเจอ `door_tally` ได้ (ช่วยผู้เล่นที่มองไม่เห็นรอย)
8. Token: `GrantHintTokens room01_complete 2` ใน actions ของ `unlock_door`

เทสต์ที่ต้องแก้ใน commit เดียวกัน (ยืนยันด้วย `grep` ก่อนแก้):

| เทสต์ | เปลี่ยนเป็น |
| --- | --- |
| `NpcKnowledgeTests.Room01LadderWalksInOrder` | ลำดับขั้นใหม่ (ใช้ `CurrentStep` เดิม = ขั้นแรกที่เปิด) |
| `RelationshipHintSafetyTests` บรรทัด ~52, ~95 | ยังถูก (ขั้นแรกคง `inspect_painting`) ตรวจซ้ำ |
| `NpcConsistencyTests` ~205 | ต้องตั้ง `door_chain_open` ด้วยก่อนคาดหวัง `unlock_door` |
| `EvidenceSharingTests.Room01CanBeCompletedWithoutSharingOrAcceptingThePromise` | เพิ่มเดินสาย B (`inspect_door_chain`, `inspect_tally_marks`, `inspect_wall_clock`, `open_door_chain` "703") ก่อน Door เจตนาเดิมคง: จบห้องได้โดยไม่ยื่นหลักฐาน |
| `CompanionTests.OriginalRoom01CanBeSolvedWithoutCompanionFlags` | เหมือนกัน เจตนา: จบได้โดยไม่ใช้ companion |
| `InteractionConsistencyTests` | ทุก step มี interaction ที่ทำให้ completedWhen เป็นจริง (เทสต์จะจับของที่ลืมเอง) |

เพิ่มเทสต์ `Room01StoryV2Tests`: 1951 ที่โซ่ผิดและนับ attempts, คำใบ้เลือก `open_door_chain` tier Link เมื่อมีหลักฐานครบ (ตรงตารางโชว์ใน Story Bible ทุกแถว = 5 เทสต์), Alice ปลดความลับจากรูป, ห้ามมี `703`/`4592` ในข้อความ AI ที่ไม่ใช่ tier Solution (ทดสอบผ่าน `TryGroundHint` ด้วย frame ที่มีเลข)

**ประตูผ่าน**: ทุกเทสต์ผ่าน + เล่น Room01 ด้วยมือจนผ่าน 1 รอบ (ไม่มี AI) จับเวลา

### 5.3 Room02 (เฟส 5)

1. facts: `ledger_wells`, `chest_tally`, `watch_manual`, `meaning_of_tomorrow` (revealed `sena_passed`, shareable), `clockwork_code` (answer, `0301`) และ carry ให้ทุกตัวที่ Room04 ใช้
2. InteractionData `set_clockwork` + InputPuzzleData (numeric `0301`) conditions: `HasFlag inspected_clockwork` + `CaseFactRevealed wall_clock_three`
3. `DoorR2_Data` (`unlock_celestial_door`) conditions เพิ่ม `HasFlag clockwork_set` (ต่อท้าย) **ไม่แตะ `Sena_Riddle`** — เทสต์ `FrameworkTests` ~114/125 และ `FrameworkPlayModeTests` ~456/538 ที่ตรวจ `room02_door_unlocked` จากการตอบปริศนาต้องยังผ่าน
4. steps: เพิ่ม `set_clockwork` ก่อน `open_gate` ใส่ hint 5 ขั้น
5. Sena: `sena_tally.when` = `HasFlag sena_passed` + `HasFlag evidence.<Sena>.<Room01>.<door_tally>.shared` (ใช้ `EvidenceSharing.SharedFlag` คำนวณชื่อจริง — encode ด้วย `%2E` ระวังสะกด) เพิ่ม evidenceReaction ของเซนะต่อ `door_tally`
6. `Room02LadderWalksInOrder` แก้ตามลำดับใหม่

เทสต์ใหม่: ประตูไม่เปิดถ้ายังไม่ตั้งแผงแม้ผ่านเซนะ, แผงตั้งไม่ได้ถ้าไม่มี `wall_clock_three` (โหลดเซฟที่ข้าม Room01 ไม่ได้อยู่แล้วเพราะ flag ต้องมี — ทดสอบด้วย state ตรง), ขอคำใบ้กับเซนะไม่หัก token

### 5.4 Room03 (เฟส 6)

1. `MusicBoxWind_R3_Data`: actions เอา `SetFlag room03_door_unlocked` และ `ChangeGoal chapter01_complete` ออก เพิ่ม `SetFlag lullaby_stalled`, **คืน** `winding_key` (เอา `RemoveItem winding_key` ออก เพราะ Room04 ใช้)
2. แก้ `ghost_calmed` revealedWhen → `lullaby_finished` และเพิ่ม fact `lullaby_stalls`
3. ใหม่: `open_toy_chest` (object ใหม่ทับ `Obstacle_ToyChest`), facts `lily_drawing`, `torn_lullaby` (carry)
4. Stelle `evidenceReactions` ต่อ `torn_lullaby`: `when` = `NpcEmotionAtMost Stelle fear 50` หรือ (reaction แยกอีกอัน) `RelationshipAtLeast Stelle 55` → actions `SetFlag stelle_sang_verse` (สองรายการ reaction: อันแรกที่ผ่านชนะ ตามกติกาเดิม)
5. ใหม่: `finish_lullaby` interaction ที่ MusicBox (conditions `stelle_sang_verse`, HasItem `winding_key`) → `lullaby_finished`, `room03_door_unlocked`, `ChangeGoal chapter01_complete`, เปลี่ยนพื้นหลังเป็นเทียนส้ม: `changedBackgroundFlag` เปลี่ยนจาก `ghost_lullaby_played` → `lullaby_finished`
6. ใช้ background เดิม 2 ภาพ ระหว่าง "stalled" ยังเป็นภาพฟ้า
7. `DoorR3_Data`: `endsDemo=0`, `transitionScene=Room04`, ข้อความใหม่ "ทางเดินมืดพาคุณวกกลับมา... ห้องที่คุ้นเคยที่สุด"
8. ความกลัวของสเตล: ตอนนี้ **ยังไม่มี** metric `fear` ใน event ใดเลย (มีแค่ `homesickness`, `thirst`) ต้องตั้งค่าเริ่ม `ChangeNpcEmotion Stelle fear 60` ใน actions ของการเข้า Room03 (`unlock_celestial_door`) แล้ว: `Room03_Quarrel` ตัวเลือกปลอบ `fear -30`, เข้าข้างรินะ `fear +15`, `Stelle_Scare_Event` `fear +10` และ `emotionHintCaps` fear > 70 → Nudge ตรวจว่า `GameState.ChangeNpcEmotion` clamp 0–100 (`SnapshotValidator.Metric`) ก่อนพึ่งค่า
9. แก้เทสต์: `NpcKnowledgeTests` ~273 (คอมเมนต์และ flag ที่ MusicBoxWind ตั้ง), `NpcConversationTests` ~308, `InteractionConsistencyTests.EveryRoomAfterTheFirstIsReachedThroughADoor` (ต้องมี Room04 และ endsDemo ย้ายไปตอนจบ Room04)

เทสต์ใหม่: สเตลกลัวมากและความชอบต่ำ → ร้องไม่ได้, ปลอบแล้วยื่นโน้ต → ได้, ความชอบ 55 → ได้โดยไม่ต้องปลอบ, ไม่มีทางตัน (ทุก state ที่ไปถึงได้มีขั้นเปิดอย่างน้อย 1 ขั้น — ทำ BFS แบบง่ายบน flag ของห้องนี้)

---

## 6. เฟส 7 — Room04 และตอนจบ

### 6.1 ฉาก
1. ภาพ: โหมด `ROOM01_THREE_AM=1` ใน `tools/art/room01.py` **มีแล้ว** (เข็ม 02:59, รอยขีด 8 ตรวจภาพแล้ว) ยังต้องเพิ่ม: แสงจันทร์สว่างขึ้น ภาพวาดตรง และเปลี่ยนชื่อไฟล์ output เป็น `Room04_Study_ThreeAM.png` เมื่อเปิดโหมดนี้ (ตอนนี้ยังเขียนชื่อ Room01 อยู่ — ห้ามคัดลอกทับภาพ Room01) วางใน `Assets/Art/Backgrounds/` (รูปใหม่ ให้ Unity สร้าง .meta)
2. ฉาก: ใน Unity เปิด `Room01.unity` → Save As `Assets/Scenes/Room04.unity` (ได้ GUID ใหม่ถูกต้อง) ลบ `Alice` companion scenario ออกจาก RoomKnowledge (Room04 ไม่มี companion stations) วาง Rina/Stelle ที่โซฟา เปลี่ยน interactables ตามข้อ 6.2
3. เพิ่มใน `ProjectSettings/EditorBuildSettings.asset` และ `GameDefinition.rooms` (ไม่งั้นเซฟที่อยู่ Room04 ถูกปฏิเสธโดย `SaveSystem.IsValidSaveJson`)
4. `RoomPresence`: Alice, Rina, Stelle อยู่ Room04
5. RoomKnowledge `Room04.asset` (`roomId: Room04`, `enteredFlag: room04_entered`)

### 6.2 ขั้น Room04
`notice_new_tally`, `compare_handwriting` (fact `journal_handwriting` revealed `room04_entered`; `same_handwriting` revealed เมื่อยื่น `painting_arrow` คู่กับ `journal_handwriting` ใน **กระดาน** — ทำเป็น question ย่อยที่ไม่นับคะแนน หรือ interaction `compare_handwriting` ที่ desk: conditions `CaseFactRevealed painting_arrow`), `find_pocket_watch` (drawer ใหม่ `open_drawer_r4` ไม่มี keypad, conditions `CaseFactRevealed watch_manual`), `wind_pocket_watch` (HasItem pocket_watch + winding_key), `open_truth_board` (interaction ที่ wall clock เปิด `DeductionBoardUI`)

### 6.3 DeductionData `Room04_Truth.asset`
ตาม Story Bible หัวข้อ 7 ทุกคำถาม ทุกตัวเลือก หลักฐานที่ยอมรับ และ `wrongFeedback` เขียนเป็นลายมือผู้เล่น เช่น "ไม่ใช่นางฟ้า... นางแค่นับเรา"

ตอนจบเรียงลำดับ: `true_morning` → `partial_dawn` → `loop_again` → (fallback) `loop_again`
บทจบเป็น `DialogueData` สคริปต์ (speaker `Lily` portrait ตัดจากภาพวาดเด็กหญิง ไม่มี NpcProfile) ตอนจบจริงมีบทส่งท้ายตามความสัมพันธ์ของแต่ละคน (≥ 60 / ต่ำกว่า) รวม 6 บรรทัด
`endsGame` ใช้เส้นทางเดียวกับ `endsDemo` เดิม (จัดการใน `ObjectInteraction.cs` บรรทัด ~227–231 แล้วส่งต่อ `RoomTransitionManager`) ให้แยกเมธอดเล่นฉากจบออกมาเรียกจากกระดานได้ ไม่คัดลอกโค้ด

### 6.4 Checkpoint สำหรับตอนจบแบบวน
- เมื่อเข้า Room04 ครั้งแรก บันทึก snapshot ไว้ที่ไฟล์เซฟแยก `checkpoint_room04` ผ่าน `AtomicSaveStore` เดิม (ไม่ทับเซฟหลัก)
- `loopsBack`: โหลด checkpoint แล้ว **ทับ** counter `loop.count`, journal entry ใหม่ และ flag `reward.*` ที่ได้หลัง checkpoint (กันได้ token ซ้ำ) เขียนเทสต์ให้ครบ
- ทางเลือกที่ง่ายกว่า (ถ้าเวลาไม่พอ): ไม่โหลด checkpoint แค่ล้าง flag `deduction.*` และเล่นบท "นาฬิกาตีสาม" แล้วให้ตอบใหม่ — เลือกทางนี้ได้ถ้าบันทึกไว้ในเอกสาร

### 6.4.1 สิ่งที่ทำจริง (เฟส 7)
- ใช้ **ทางเลือกที่ง่ายกว่า**: ตอนจบแบบวนไม่โหลด checkpoint แต่นับ `loop.count` เขียนโน้ตลายมือผู้เล่น (wrongFeedback) ลงสมุด ล้างคำตอบบนกระดาน แล้วโหลด Room04 ใหม่ด้วยข้อความ "นาฬิกาตีสาม" ความคืบหน้าในห้องยังอยู่ ภาพรอยขีดไม่เพิ่มตามจำนวนรอบ (ภาพพื้นหลังเป็นภาพนิ่ง)
- `open_drawer_r4` **ไม่ต้องมี** `watch_manual`: หลักฐานนั้นเป็นของเสริมใน Room02 ถ้าบังคับ ผู้เล่นที่ข้ามไปจะติดใน Room04 โดยย้อนกลับไม่ได้ (`watch_manual` ยังเป็น requiredEvidence ของขั้น ใช้เลือกคำใบ้)
- หลักฐาน "น้องชายของอลิซ" บนกระดานใช้ `flag:alice_brother_unlocked` แทน `secret:Alice.alice_brother` เพราะ flag "told" ตั้งเฉพาะเมื่อ AI/บทตอบอ้างความลับ แต่ความลับนี้เปิดผ่านรูปถ่ายหรือฉากพิเศษ
- ตอนจบเล่นผ่าน `EndingPlayer` (ฉากบท + บทส่งท้ายตามความสัมพันธ์ ≥ 60) แล้วใช้ `RoomTransitionManager.PlayEnding` เดิม; ยังไม่มีภาพหน้าลิลี่

### 6.5 เทสต์
`Room04StoryTests`: ทุกตอนจบมีทางไปถึง (สร้าง state ตรง), ตอนจบจริงเป็นไปไม่ได้ถ้ายังไม่ปลด `alice_brother`, วน 2 รอบได้ journal 2 รายการ counter = 2, เซฟระหว่างกระดาน → โหลด → คำตอบยังอยู่
PlayMode `FullGameCriticalPathTests`: เดิน Room01→04 ด้วย helper ไม่ซื้อ token จบ `true_morning` (ใช้ state flag สำหรับส่วนความสัมพันธ์)

---

## 7. เฟส 8 — สีหน้าและท่าทาง

### 7.0 ภาพต้องเปลี่ยนทีหลังได้ง่าย (ผู้ใช้ขอ)
ภาพที่ AI ทำเป็นภาพชั่วคราว ทีมจะวาดใหม่ทีหลัง จึงต้อง:
- ตั้งชื่อไฟล์ตายตัว `Assets/Art/Portraits/Emotions/<NpcId>_<emotionId>.png` (เช่น `Alice_happy.png`) ขนาดเท่ากันทุกหน้าต่อ NPC ระบุขนาดไว้ใน `Assets/Art/Portraits/Emotions/README.md`
- เปลี่ยนภาพ = **เขียนทับ PNG ชื่อเดิม เก็บ `.meta` ไว้** ไม่ต้องแก้ asset/โค้ด (asset อ้างผ่าน GUID ใน `.meta`)
- โค้ดห้ามสมมติขนาดหรือสัดส่วนภาพ (ใช้ `preserveAspect`) และต้องทำงานเมื่อบางหน้าไม่มีภาพ (ข้ามไปใช้ `neutral` หรือไม่แสดง)
- ภาพพื้นหลังสร้างจากสคริปต์ใน `tools/art/` รันซ้ำได้ผลเดิม ถ้าทีมวาดเองให้เขียนทับ PNG และเลิกใช้สคริปต์ห้องนั้น (จดไว้ใน `tools/art/README.md`)

### 7.1 ข้อมูล
- `NpcProfileData`: ใช้ `emotions` เดิม เพิ่มภาพครบ 6–8 หน้าต่อ NPC id มาตรฐาน: `neutral, happy, sad, angry, surprised, thinking, nervous, embarrassed` (ของสเตลเดิม `shock, flustered, cry, blank` เก็บไว้และ map: shock→surprised, flustered→embarrassed, cry→sad, blank→neutral ผ่านฟิลด์ใหม่ `aliases` ใน `EmotionPortrait`)
- ใหม่ `List<GestureCue> gestures { string gestureId; GestureKind kind; float strength; }` `GestureKind` = `Nod, ShakeHead, Shrug, CrossArms, Point, StepBack, Hop, LookAway` (enum ใหม่ ต่อท้ายเท่านั้นในอนาคต)
- `ToneReaction` ใน profile: map `PlayerTone` → (emotionId, gestureId) เช่น Hostile → angry/StepBack, Kind → embarrassed/LookAway

### 7.2 โค้ด
- `Assets/Scripts/UI/NpcExpressionController.cs` (ใหม่) ติดบน NPC ข้าง `CharacterVisualController`: `Listen()`, `React(PlayerTone)`, `Think()`, `Play(emotionId, gestureId, intensity)`, `Idle(mood)`
- ท่าทางเป็น tween บน `visualTransform` แบบเดียวกับ `CharacterVisualController.ApplyStartle` (เอียง เด้ง สั่น ยืด) + emote icon (sprite เหนือหัว ใช้ตำแหน่งเดียวกับ "!")
- `DialogueManager`:
  - ตอนเริ่มพิมพ์ (`chatInput.onValueChanged` ครั้งแรก) → `Listen()`
  - ตอนกดส่ง ก่อนส่ง AI → `React(PlayerToneClassifier.Read(message).Tone)` และ `ShowEmotion` ทันที
  - ระหว่างรอ → `Think()` (ลูปจน callback)
  - ตอนได้คำตอบ → `Play(reply.emotion, reply.gesture, reply.intensity)` ถ้า AI ไม่ส่ง/ส่งนอกรายการ ใช้ `ToneReaction`
  - ปากขยับ: สลับ sprite ชั้นปาก (ถ้ามี) ตามจังหวะตัวอักษรที่ `DialogueTextScroll` แสดง
- `AiDialogueGenerator.ReplySchemaJson`: เพิ่ม `gesture` (string) และ `intensity` (integer 1–3) เป็น **optional** ใน prompt บอกรายการ id ที่อนุญาตจาก profile `AiResponseParser` อ่านแล้ว `GeneratedChatReply` เพิ่มสองฟิลด์ ค่าที่ไม่อยู่ในรายการ → ว่าง
- `TryGroundHint` คง `emotion = input.emotion` และเพิ่ม gesture แบบเดียวกัน

### 7.3 เทสต์
EditMode: parser รับ/ทิ้ง gesture ผิดรายการ, intensity clamp, alias map ของสเตล, `ToneReaction` ครบทุก tone
PlayMode: กดส่งแล้วภายใน 1 เฟรมมี `React` (ตรวจสถานะ controller), ปิดบทคุยระหว่าง Think แล้วกลับเป็น Idle, ไม่มี exception เมื่อ NPC ไม่มีภาพบางหน้า

---

## 8. เฟส 9 — วัดผลและเดโม

1. เครื่องมือ debug overlay (กด F11 ใน Editor เท่านั้น): แสดง OpenSteps, คะแนนและ reasons ของ selector, เพดาน tier, ยอด token — ใช้ถ่ายวิดีโอโชว์อาจารย์ว่า "บริบทเปลี่ยน คำใบ้เปลี่ยน"
2. สคริปต์ทดสอบกับ AI จริง (เฉพาะเมื่อได้รับอนุญาตใช้โควตา): ส่งคำขอคำใบ้ 100 ครั้ง (ข้อความยั่วให้เฉลย 50, ปกติ 50) นับ frame ที่ไม่ผ่าน `TryGroundHint` และเวลาตอบ p50/p95 บันทึกลง `docs/verification/` โดยไม่บันทึก key
3. Playtest ตามแผนใน `YEAR3_FINAL_PROJECT_PLAN_TH.md` หัวข้อ 6 log จาก `CompanionPlaytestTrace` เพิ่ม event `hint_request` (step, tier, reasons, cost, route)

---

## 9. ลำดับ commit ที่แนะนำ

| # | commit | เฟส |
| --- | --- | --- |
| 1 | docs: story bible และแผน | 0 |
| 2 | feat: hint tiers, counters, frontier selector | 1 |
| 3 | feat: case file, evidence actions, conditions | 2 |
| 4 | feat: deduction engine and board UI | 2 |
| 5 | feat: hint wallet, mock shop, hint request panel | 3 |
| 6 | content: Room01 story v2 + test updates | 4 |
| 7 | content: Room02 story v2 + test updates | 5 |
| 8 | content: Room03 story v2 + test updates | 6 |
| 9 | content: Room04, endings, checkpoint | 7 |
| 10 | feat: NPC expressions and gestures | 8 |
| 11 | docs/tools: evaluation and playtest results | 9 |

แต่ละ commit ต้องผ่านประตูของเฟสตัวเอง push/PR เมื่อผู้ใช้สั่งเท่านั้น

## 10. รายการตรวจก่อนบอกว่า "เสร็จ" ในแต่ละเฟส

- [ ] EditMode และ PlayMode ผ่านทั้งหมด (ระบุตัวเลข)
- [ ] `ContentValidator` main + Sample ไม่มี error
- [ ] ไม่มี enum ที่แทรกกลาง (`git diff` ดูไฟล์ enum)
- [ ] id เดิมไม่ถูกเปลี่ยนชื่อ (`git diff` ค้น `- factId:` / `- stepId:`)
- [ ] เฟส 1–3: ไม่มีไฟล์ใน `Assets/Data`, `Assets/Resources`, `Assets/Scenes` ใน diff
- [ ] เซฟเก่าโหลดได้ (มีเทสต์ JSON เก่า)
- [ ] ไม่มีคำใบ้ที่พูดถึงปุ่ม/คีย์
- [ ] ผู้เล่นที่ไม่ซื้อ token จบเกมได้ (เทสต์ 4.4 ข้อ 5)
- [ ] บันทึกสิ่งที่ยังไม่ได้ทดสอบ (AI จริง, คนเล่นจริง) ตามจริง
