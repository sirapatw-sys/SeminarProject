using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// What a typed player message is trying to do. The keyword lists are about
/// the Thai language, not about any one NPC, so they live here once and the
/// per-NPC reactions live in NpcProfileData.
/// </summary>
[Flags]
public enum PlayerIntent
{
    None = 0,
    Hostile = 1 << 0,
    Apology = 1 << 1,
    Greeting = 1 << 2,
    AskingHint = 1 << 3,
    Thanks = 1 << 4,
    Feelings = 1 << 5,
    Comfort = 1 << 6,

    /// <summary>Pushing the NPC away: cold, distancing, refusing closeness.</summary>
    Cold = 1 << 7,
}

public static class PlayerIntentClassifier
{
    // Whether a message is rude or cold is decided in one place,
    // PlayerToneClassifier, which reads the whole sentence (negation,
    // sarcasm, who it is aimed at). The lists below are simple topics.

    private static readonly string[] ApologyWords =
    {
        "ขอโทษ", "ขออภัย", "ดีกันนะ", "ไม่ได้ตั้งใจ", "sorry",
    };

    private static readonly string[] GreetingWords =
    {
        "สวัสดี", "หวัดดี", "ดีครับ", "ดีค่ะ", "ดีจ้า", "hello", "hi", "hey",
    };

    private static readonly string[] GenericHelpWords =
    {
        "ช่วยด้วย", "ช่วยหน่อย", "ช่วยเรา", "ช่วยฉัน", "ช่วยผม",
        "ทำอะไรต่อ", "ไปไหนต่อ", "ไปทางไหน", "ติดปริศนา", "ติดด่าน", "ไปต่อไม่ได้", "หาไม่เจอ",
        "แก้ยังไง", "รหัสอะไร", "ดูตรงไหน", "กุญแจอยู่ไหน",
        "help me", "need help", "can you help",
    };
    // "เธอช่วยผมได้มากเลย" and "ขอบใจที่ช่วยผม" thank the NPC; they ask for nothing.
    private static readonly Regex GenericHelpRequest = R(
        "(?<!ที่)(?:" + string.Join("|", Array.ConvertAll(GenericHelpWords, Regex.Escape)) + @")(?!\s*ได้\s*(?:เยอะ|มาก))");

    // Saying you are stuck is asking for help, however it is worded:
    // "ไม่รู้จะทำยังไงต่อดี", "ตันแล้ว", "ไปต่อไม่ถูก", "what now?".
    // Treated like the generic requests above (feelings elsewhere in the
    // message still win, "no hints" still holds).
    private static readonly Regex StuckRequest = R(
        @"ไม่รู้(?:ว่า)?\s*(?:จะ|ต้อง|ควร)\s*(?:ทำ(?!ตัว|ใจ)|ไป|เริ่ม|หา|ดู|เล่น)|" +
        @"(?:ทำ|ไป|เล่น|เริ่ม)\s*(?:ยังไง|ไง|อย่างไร|อะไร|ไหน|ตรงไหน|ทางไหน)\s*ต่อ|" +
        @"ต่อ\s*(?:จากนี้|ไป)?\s*(?:ต้อง|ควร|จะ)?\s*(?:ทำ|ไป)\s*(?:อะไร|ยังไง|อย่างไร|ไหน)|" +
        @"(?:ทาง)?ตัน(?:เลย|อยู่|จริง|\s*$)|(?:คิด|นึก)ไม่ออก(?!ว่าจะ(?:คุย|พูด|ตอบ))|ไปต่อไม่(?:ได้|ถูก|เป็น)|" +
        @"(?:ทำ|เริ่ม|ไป)\s*(?:จาก)?\s*(?:ยังไง|ไง|อย่างไร|อะไร|ไร|ไหน|ตรงไหน|ทางไหน)\s*ก่อนดี|" +
        @"ไม่มี(?:ไอเดีย|ทางไป)|งงไปหมด|ติดอยู่ตรงนี้|ขั้น(?:ต่อไป|ถัดไป)|" +
        @"\b(?:stuck|no\s+idea\s+what|what\s+now|what\s+next|i'?m\s+lost|(?:don'?t|do\s+not)\s+know\s+what\s+to\s+do|not\s+sure\s+what\s+to\s+do)\b");

    // Help with feelings is not puzzle help. A real object/action question or
    // explicit hint request still wins in a message that also mentions feelings.
    private const string SocialTopics =
        @"(?:รู้สึก|ความรู้สึก|คิดถึง|กลัว|เหงา|เหนื่อย|เสียใจ|สงบใจ|ใจเย็น|หายใจ|ปลอบ|กำลังใจ|คุยเป็นเพื่อน|ความทรงจำ|บ้าน|ครอบครัว|" +
        @"\b(?:feel(?:ing)?s?|emotions?|moods?|calm|breathe|breathing|comfort|company|talk|heart|cope|coping|remember|memories|miss|fear|afraid|lonely|loneliness|homesick(?:ness)?|home|family)\b)";
    private static readonly Regex SocialTopic = R(SocialTopics);
    private static readonly Regex Clauses = R(@"[\r\n.!?;,:]+|\b(?:and|but|then|instead|actually)\b|แต่(?:ว่า)?|แล้ว(?:ก็)?|และ");
    private const string ThaiRefusal = @"(?:ไม่(?:ต้อง|อยาก(?:ได้)?|เอา|ขอ|ต้องการ)|อย่า(?:เพิ่ง)?|งด)";
    private const string EnglishRefusal = @"\b(?:do\s+not|don't|dont|not)\s+(?:(?:need|want)\s+(?:(?:you|anyone)\s+to\s+)?)?";
    private static readonly Regex HintDecline = R(
        ThaiRefusal + @"(?:\s*(?:ให้|ช่วย|มา|บอก|เธอ|คุณ)){0,4}\s*(?:คำ)?ใบ้|" +
        @"\b(?:no(?:\s+more)?|without)\s+hints?\b|\bno\s+need\s+(?:for\s+)?(?:a\s+)?hints?\b|" +
        EnglishRefusal + @"(?:(?:give|offer|provide|tell|show)(?:\s+(?:me|us))?\s+)?(?:(?:a|any|the)\s+)?hints?\b");
    private static readonly Regex ExplicitHintRequest = R(
        @"(?:ขอ|ช่วย|บอก|ให้|อยากได้|ต้องการ|มี).{0,12}(?:คำ)?ใบ้|^\s*(?:คำ)?ใบ้.{0,16}$|" +
        @"\b(?:give|offer|provide|tell|show|need|want|use|have|get)(?:\s+(?:me|us))?\s+(?:(?:a|the|some|any)\s+)?hints?\b|" +
        @"\b(?:can|could|would)\s+you\s+hint\b|\bhint\s+(?:me|us)\b|^\s*(?:any\s+|a\s+)?hints?(?:\s+please)?\s*$");
    private static readonly Regex RequestDecline = R(
        ThaiRefusal + @"(?:\s*(?:มา|ให้|เธอ|คุณ)){0,3}\s*(?:บอก|ช่วย|ให้)|" +
        EnglishRefusal + @"(?:give|tell|show|help)\b");

    // Bind a question to its object, not to an unrelated noun elsewhere in the
    // sentence (e.g. "Where is your home outside this room?").
    private static readonly string[] GameplaySubjects =
    {
        "ประตู", "ลิ้นชัก", "กุญแจ", "แม่กุญแจ", "ปริศนา", "รหัส", "ด่าน", "ห้องนี้", "ทางออก",
        "door", "drawer", "key", "keys", "lock", "puzzle", "code", "level", "this room", "exit",
    };
    private const string ThaiAction = @"(?:เปิด|ปลดล็อ[คก]?|ไข|ใช้|แก้|ผ่าน|หา|ค้น|สำรวจ|ตรวจ|อ่าน|หมุน|หยิบ|เริ่ม)";
    private const string QuestionGap = @"(?:(?!" + SocialTopics + @").)";
    private const string ThaiMethod = @"(?:ยังไง|อย่างไร|ได้ไง|ด้วยอะไร|กับอะไร|ที่ไหน|ตรงไหน|วิธี)";
    private const string EnglishAction = @"\b(?:open(?:s|ed|ing)?|unlock(?:s|ed|ing)?|use|using|solve|solving|inspect|search|find|read|turn|take|pick|escape|leave|pass|go)\b";
    // "What do we do?" with nothing else in the sentence. Without "ดี", "ต้อง",
    // "ควร" or a we/I subject it may be about the NPC ("ทำอะไรอยู่"), so it is not one.
    private const string PlayerSubject = @"(?:พวกเรา|เรา|ผม|ฉัน|หนู|ข้า|กู)";
    private const string AskingOpinion = @"^\s*(?:(?:เธอ|คุณ|นาย)\s*(?:คิด)?ว่า\s*|คิดว่า\s*|ช่วยคิด\s*(?:หน่อย|ที)?\s*(?:สิ|นะ)?\s*)?";
    private const string WhatOrHow = @"(?:ยังไง|ไง|อย่างไร|อะไร|ไร)";
    private const string EndParticles = @"\s*(?:กัน|ครับ|คับ|ค่ะ|คะ|นะ|ล่ะ|ละ|อ่ะ|อะ|เนี่ย|เหรอ|หรอ|วะ|\s)*[?.!]*\s*$";
    private static readonly Regex WhatNowQuestion = R(
        AskingOpinion + PlayerSubject + @"?\s*(?:(?:จะ|ควร|ต้อง)\s*)*(?:ทำ|เอา)\s*" + WhatOrHow + @"\s*(?:กัน)?\s*ดี" + EndParticles + "|" +
        AskingOpinion + PlayerSubject + @"?\s*(?:จะ)?\s*(?:ควร|ต้อง)(?:จะ)?\s*(?:ทำ|เอา)\s*" + WhatOrHow + @"(?:\s*(?:ได้)?บ้าง|\s*กันแน่)?" + EndParticles + "|" +
        AskingOpinion + PlayerSubject + @"\s*(?:จะ)?\s*(?:ทำ|เอา)\s*" + WhatOrHow + @"\s*(?:ได้)?(?:บ้าง)?" + EndParticles + "|" +
        AskingOpinion + PlayerSubject + @"?\s*(?:(?:จะ|ควร|ต้อง)\s*)*(?:เริ่ม|ไป)\s*(?:จาก)?\s*(?:ที่)?(?:ไหน|ตรงไหน|อะไร|ยังไง)\s*(?:กัน)?\s*ดี" + EndParticles + "|" +
        @"^\s*what\s+(?:do|should|can)\s+(?:i|we)\s+do(?:\s+(?:first|now|here))?[?.!]*\s*$");

    // Asking the way out needs no object: "จะออกไปยังไง", "how do we get out".
    // "ดูออกได้ไง" (how could you tell) is another word altogether.
    private const string LeaveAction = @"(?<!ดู|มอง|อ่าน|คิด|นึก|แยก|จำ|เดา|พูด|ร้อง|บอก)(?:ออก|หนี)(?:\s*(?:ไป|จาก|ได้)|(?=\s*(?:ยังไง|อย่างไร|ทางไหน|ตรงไหน)))";
    private static readonly Regex WayOutQuestion = R(
        LeaveAction + QuestionGap + @"{0,24}(?:ยังไง|อย่างไร|ได้ไง|ทางไหน|ตรงไหน)|" +
        @"มี\s*(?:ทางออก|ทางหนี|วิธีออก)" + QuestionGap + @"{0,12}(?:ไหม|มั้ย|หรือเปล่า|รึเปล่า)|" +
        @"(?:วิธี|ทำยังไง|ทำไง|ทำอย่างไร)" + QuestionGap + "{0,12}" + LeaveAction + "|" +
        @"\bhow\b" + QuestionGap + @"{0,24}\b(?:get\s+(?:out|away)|escape|leave)\b");

    private static readonly Regex BareHelpQuestion = R(
        @"^\s*(?:ทำยังไง|ทำไง|ทำอย่างไร|ต้องทำอะไร|หาอะไร|what\s+to\s+do(?:\s+next)?|" +
        @"what\s+(?:do|should)\s+(?:i|we)\s+do(?:\s+next)?|where\s+should\s+(?:i|we)\s+go|how\s+to\s+proceed)" +
        @"\s*(?:ครับ|ค่ะ|คะ|นะ|ดี)?[?.!]*\s*$");
    private static readonly Regex EnglishSubject = new Regex(@"^[a-z ]+$", RegexOptions.CultureInvariant);
    private static readonly Regex DefaultGameplayQuestion = R(BuildGameplayQuestion(null));
    private static readonly Regex ExplorationQuestion = R(
        @"(?:เริ่ม|สำรวจ|ค้นหา)" + QuestionGap + @"{0,24}(?:ตรงไหน|ที่ไหน|อย่างไร|ยังไง)|" +
        @"(?:ควร|ต้อง).{0,12}(?:เริ่มสำรวจ|สำรวจ)|\b(?:where|how)\s+(?:do|should|can)\s+(?:i|we)\s+(?:start|explore)\b");

    private static readonly string[] ThanksWords =
    {
        "ขอบคุณ", "ขอบใจ", "thank",
    };

    private static readonly string[] FeelingWords =
    {
        "เป็นไง", "เป็นอย่างไร", "รู้สึก", "กลัว", "โอเคไหม", "ไหวไหม",
        "เหนื่อย", "ไม่เป็นไรนะ",
    };

    private static readonly string[] ComfortWords =
    {
        "ไม่ต้องกลัว", "ใจเย็น", "อยู่ด้วย", "ปกป้อง", "ไม่เป็นไร", "ไม่ต้องห่วง",
        "ฉันอยู่นี่", "ปลอดภัย",
    };

    public static PlayerIntent Classify(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return PlayerIntent.None;
        }

        string text = message.ToLowerInvariant();
        PlayerIntent intent = PlayerIntent.None;
        ToneReading tone = PlayerToneClassifier.Read(message);
        if (tone.Tone == PlayerTone.Hostile) intent |= PlayerIntent.Hostile;
        if (tone.Tone == PlayerTone.Cold) intent |= PlayerIntent.Cold;
        if (ContainsAny(text, ApologyWords)) intent |= PlayerIntent.Apology;
        if (ContainsAny(text, GreetingWords)) intent |= PlayerIntent.Greeting;
        if (IsAskingForHint(message)) intent |= PlayerIntent.AskingHint;
        if (ContainsAny(text, ThanksWords)) intent |= PlayerIntent.Thanks;
        if (ContainsAny(text, FeelingWords)) intent |= PlayerIntent.Feelings;
        if (ContainsAny(text, ComfortWords)) intent |= PlayerIntent.Comfort;
        return intent;
    }

    private static readonly Regex Question = R(
        @"ไหม|มั้ย|มั๊ย|ไม๊|(?:หรือ|รึ)(?:เปล่า|ยัง|ไม่)|เหรอ|หรอ(?!ก)|อะไร|ใคร|ทำไม|ยังไง|อย่างไร|กี่|" +
        @"เท่าไ(?:ห)?ร่|เมื่อไ(?:ห)?ร่|ไหน|[?？]|\b(?:who|what|when|where|why|how|which|(?:do|did|are|were|can|could|will|would|have)\s+you)\b");

    /// <summary>The message asks the NPC something, so a stock line must not ignore that.</summary>
    public static bool IsQuestion(string message)
    {
        return !string.IsNullOrWhiteSpace(message) && Question.IsMatch(NormalizeHintText(message));
    }

    public static bool IsHostile(string message)
    {
        return (Classify(message) & PlayerIntent.Hostile) != 0;
    }

    /// <summary>Hostile or cold: the message pushes the NPC away.</summary>
    public static bool IsNegative(PlayerIntent intent)
    {
        return (intent & (PlayerIntent.Hostile | PlayerIntent.Cold)) != 0;
    }

    public static bool IsAskingForHint(string message)
    {
        return IsAskingForHint(message, null);
    }

    /// <summary>Room-authored nouns extend detection without hardcoding each room here.</summary>
    public static bool IsAskingForHint(string message, IEnumerable<string> gameplaySubjects)
    {
        return IsAskingForHint(message, gameplaySubjects, null);
    }

    /// <summary>Opt-in activity topics do not turn a request for cooperation into a main-puzzle hint.</summary>
    public static bool IsAskingForHint(string message, IEnumerable<string> gameplaySubjects, IEnumerable<string> companionSubjects)
    {
        return ReadHintRequest(NormalizeHintText(message), gameplaySubjects, companionSubjects);
    }

    private static readonly Regex CompanionRequest = R(
        @"ช่วย|(?:คำ)?ใบ้|วิธี|ยังไง|อย่างไร|ได้ไหม|ได้หรือ|คืออะไร|ทำอะไร|สำเร็จ|เสร็จ|เปิด|สถานะ|" +
        @"\b(?:help|hint|how|what|can|could|would|open|opened|done|finished|complete|completed|status)\b");
    private static readonly Regex ActivityLocation = R(@"(?:ใน|ข้าง|ใกล้|ด้านหน้า|ด้านหลัง|หน้า|หลัง)\s*(?:ห้องนี้|ประตู|ลิ้นชัก)|\b(?:in|near|beside|by|behind|next\s+to|in\s+front\s+of)\s+(?:the\s+)?(?:this\s+room|room|door|drawer)\b");
    internal static string WithoutActivityLocations(string text) { return ActivityLocation.Replace(text, " "); }

    public static bool IsCompanionRequest(string message, IEnumerable<string> companionSubjects)
    {
        foreach (string clause in Clauses.Split(NormalizeHintText(message)))
        {
            if (!MentionsSubject(clause, companionSubjects) || RequestDecline.IsMatch(clause)) continue;
            foreach (Match request in CompanionRequest.Matches(clause))
            {
                bool negated = false;
                foreach (Match deny in HintDecline.Matches(clause))
                    if (request.Index < deny.Index + deny.Length && deny.Index < request.Index + request.Length)
                    { negated = true; break; }
                if (!negated) return true;
            }
        }
        return false;
    }

    private static bool MentionsSubject(string text, IEnumerable<string> subjects)
    {
        var patterns = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
        AddSubjects(subjects, patterns, seen);
        foreach (string pattern in patterns) if (Regex.IsMatch(text, pattern, RegexOptions.CultureInvariant)) return true;
        return false;
    }

    private const int GameplayQuestionCacheLimit = 32;
    private static readonly Dictionary<string, Regex> GameplayQuestionCache = new Dictionary<string, Regex>(StringComparer.Ordinal);
    private static readonly Queue<string> GameplayQuestionCacheOrder = new Queue<string>();
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetQuestionCache()
    {
        GameplayQuestionCache.Clear(); GameplayQuestionCacheOrder.Clear();
    }

    private static Regex GetGameplayQuestion(IEnumerable<string> roomSubjects)
    {
        if (roomSubjects == null) return DefaultGameplayQuestion;
        var subjects = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string subject in roomSubjects)
        {
            string term = NormalizeHintText(subject).Trim();
            if (term.Length > 0 && seen.Add(term)) subjects.Add(term);
        }
        if (subjects.Count == 0) return DefaultGameplayQuestion;
        subjects.Sort(StringComparer.Ordinal);
        var key = new StringBuilder();
        foreach (string subject in subjects) key.Append(subject.Length).Append(':').Append(subject);
        string cacheKey = key.ToString();
        Regex question;
        if (GameplayQuestionCache.TryGetValue(cacheKey, out question)) return question;
        question = R(BuildGameplayQuestion(subjects));
        if (GameplayQuestionCache.Count >= GameplayQuestionCacheLimit)
            GameplayQuestionCache.Remove(GameplayQuestionCacheOrder.Dequeue());
        GameplayQuestionCache.Add(cacheKey, question); GameplayQuestionCacheOrder.Enqueue(cacheKey);
        return question;
    }

    private static bool IsBareHelp(string clause)
    {
        return BareHelpQuestion.IsMatch(clause) || WhatNowQuestion.IsMatch(clause);
    }

    /// <summary>
    /// The message without the NPC's name called at its start or end, so
    /// "อลิซ ทำยังไงดี" reads the same as "ทำยังไงดี". A name inside the
    /// sentence stays: there it is what the sentence is about.
    /// </summary>
    public static string WithoutAddress(string message, IEnumerable<string> names)
    {
        if (string.IsNullOrWhiteSpace(message) || names == null) return message;
        var terms = new List<string>();
        foreach (string name in names)
        {
            string term = NormalizeHintText(name).Trim();
            if (term.Length > 1 && !terms.Contains(term)) terms.Add(term);
        }
        if (terms.Count == 0) return message;
        terms.Sort((a, b) => b.Length.CompareTo(a.Length));
        string any = "(?:" + string.Join("|", terms.ConvertAll(Regex.Escape)) + @")(?![a-z\u0E31\u0E34-\u0E3A\u0E47-\u0E4E])";
        string text = Regex.Replace(NormalizeHintText(message),
            @"^\s*(?:(?:เฮ้|นี่|เออ|เอ่อ|โอเค|คุณ|พี่|น้อง|hey|hi|ok|okay)[\s,]*)?" + any + @"[\s,.!?:]*(?:(?:จ๋า|จ๊ะ|ครับ|คะ|ค่ะ)[\s,]+)?", "",
            RegexOptions.CultureInvariant);
        text = Regex.Replace(text, @"[\s,]+" + any + @"[\s,.!]*(\??)\s*$", "$1", RegexOptions.CultureInvariant);
        return string.IsNullOrWhiteSpace(text) ? message : text;
    }

    private static bool ReadHintRequest(string message, IEnumerable<string> roomSubjects, IEnumerable<string> companionSubjects)
    {
        if (string.IsNullOrWhiteSpace(message)) return false;
        Regex question = GetGameplayQuestion(roomSubjects);
        bool social = SocialTopic.IsMatch(message);
        bool asking = false, genericHelp = false, declined = false, activityTopic = false;
        var mainSubjects = new List<string>(GameplaySubjects);
        if (roomSubjects != null) mainSubjects.AddRange(roomSubjects);
        mainSubjects.RemoveAll(term => term == "ห้องนี้" || term == "this room" ||
            MentionsSubject(NormalizeHintText(term), companionSubjects));
        foreach (string clause in Clauses.Split(message))
        {
            bool mentionsActivity = MentionsSubject(clause, companionSubjects);
            // A location is not the target of the request ("box beside the door").
            string targets = mentionsActivity ? WithoutActivityLocations(clause) : clause;
            bool mainTarget = MentionsSubject(targets, mainSubjects);
            bool activityOnly = mentionsActivity && !mainTarget;
            if (mentionsActivity) activityTopic = activityOnly;
            MatchCollection declines = HintDecline.Matches(clause);
            int lastDecline = declines.Count > 0 ? declines[declines.Count - 1].Index : -1;
            int lastRequest = -1;
            foreach (Match request in ExplicitHintRequest.Matches(clause))
            {
                bool negated = false;
                foreach (Match deny in declines)
                    if (request.Index < deny.Index + deny.Length && deny.Index < request.Index + request.Length)
                    { negated = true; break; }
                if (!negated) lastRequest = request.Index;
            }
            // A later explicit request can retract a refusal. An indirect
            // question cannot silently undo "no hints", even in a later clause.
            if (lastDecline > lastRequest)
            { declined = true; asking = false; genericHelp = false; continue; }
            // A later activity target resolves an earlier, otherwise unbound
            // "help me". Never erase an explicit hint or main-puzzle question.
            if (activityOnly) { genericHelp = false; continue; }
            if (lastRequest >= 0)
            { declined = false; asking = true; continue; }
            if (declined || RequestDecline.IsMatch(clause)) continue;
            if (activityTopic && !mainTarget &&
                (GenericHelpRequest.IsMatch(clause) || IsBareHelp(clause))) continue;
            if (question.IsMatch(clause) ||
                ((ExplorationQuestion.IsMatch(clause) || WayOutQuestion.IsMatch(clause)) && !SocialTopic.IsMatch(clause)))
            { asking = true; continue; }
            // Bare/general help may refer to another clause's loneliness or
            // anxiety. Specific puzzle requests above are not suppressed.
            if (!social &&
                (GenericHelpRequest.IsMatch(clause) || IsBareHelp(clause) || StuckRequest.IsMatch(clause)))
            {
                if (mainTarget || StuckRequest.IsMatch(clause)) asking = true;
                else genericHelp = true;
            }
        }
        return asking || genericHelp;
    }

    private static string BuildGameplayQuestion(IEnumerable<string> roomSubjects)
    {
        var nouns = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        AddSubjects(GameplaySubjects, nouns, seen);
        AddSubjects(roomSubjects, nouns, seen);
        string subject = "(?:" + string.Join("|", nouns) + ")";
        return ThaiAction + QuestionGap + "{0,24}" + subject + QuestionGap + "{0,24}" + ThaiMethod + "|" +
            subject + QuestionGap + "{0,16}" + ThaiAction + QuestionGap + "{0,24}" + ThaiMethod + "|" +
            subject + QuestionGap + @"{0,12}(?:ต้อง|ควร)?\s*ทำ\s*(?:ยังไง|อย่างไร|อะไร)(?:ต่อ)?|" +
            @"(?:วิธี|ทำยังไง|ทำอย่างไร)" + QuestionGap + "{0,12}" + ThaiAction + QuestionGap + "{0,24}" + subject + "|" +
            subject + QuestionGap + @"{0,16}(?:อยู่|ซ่อน|เก็บ|หา)" + QuestionGap + @"{0,20}(?:ที่ไหน|ตรงไหน|ไหน)|" +
            @"\b(?:(?:how|what|which)\b|(?:can|could|would)\s+(?:you|i|we)\b)" + QuestionGap + "{0,48}" + EnglishAction + QuestionGap + "{0,24}" + subject + "|" +
            @"\bwhere\b" + QuestionGap + @"{0,24}\b(?:is|are|find|look|search)\b" + QuestionGap + "{0,24}" + subject + "|" +
            @"\b(?:tell|show|give)\s+(?:me|us)\b" + QuestionGap + "{0,32}" + subject;
    }

    private static void AddSubjects(IEnumerable<string> subjects, List<string> nouns, HashSet<string> seen)
    {
        if (subjects == null) return;
        foreach (string subject in subjects)
        {
            string term = NormalizeHintText(subject).Trim();
            if (term.Length == 0 || !seen.Add(term)) continue;
            // "key" in "monkey" must not turn a personal question into a hint.
            string pattern = Regex.Escape(term);
            if (EnglishSubject.IsMatch(term)) pattern = @"(?<![a-z])" + pattern + @"(?![a-z])";
            nouns.Add(pattern);
        }
    }

    private static string NormalizeHintText(string message)
    {
        string source = message ?? string.Empty;
        try { source = source.Normalize(NormalizationForm.FormKC); }
        catch (ArgumentException) { /* Keep malformed user text safe to classify. */ }
        var text = new StringBuilder(source.Length);
        foreach (char c in source)
            if (char.GetUnicodeCategory(c) != UnicodeCategory.Format)
                text.Append(c == '\u2019' || c == '\u2018' ? '\'' : c);
        return text.ToString().ToLowerInvariant();
    }

    private static Regex R(string pattern)
    {
        // FormKC also decomposes Thai sara am (ำ). Normalize both authored
        // patterns and input, without changing regex escapes or other intents.
        try { pattern = pattern.Normalize(NormalizationForm.FormKC); }
        catch (ArgumentException) { /* A malformed room alias may stay literal. */ }
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    public static bool ContainsAny(string source, string[] values)
    {
        if (string.IsNullOrEmpty(source) || values == null)
        {
            return false;
        }

        foreach (string value in values)
        {
            if (!string.IsNullOrEmpty(value) &&
                source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }
}
