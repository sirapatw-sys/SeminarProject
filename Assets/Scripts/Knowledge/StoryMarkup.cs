using System.Text.RegularExpressions;

namespace MysteryGame.Knowledge
{
    /// <summary>
    /// Light markup for authored story text (PR #9 playtest: the words that
    /// matter got lost in long descriptions).
    /// <list type="bullet">
    /// <item><c>[[pocket watch]]</c> marks what moves the story on (an item
    /// found, a clue); it is shown highlighted.</item>
    /// <item>A line starting with <c>##</c> is a moment to stop on; the
    /// dialogue box shows it larger.</item>
    /// </list>
    /// The dialogue box and the journal draw <see cref="ToRich"/>; anything
    /// else (NPC speech, the keypad, the AI) gets <see cref="Plain"/>.
    /// </summary>
    public static class StoryMarkup
    {
        public const string HighlightColor = "#FFD45A";
        private const string EmphasisPrefix = "##";

        private static readonly Regex Highlight = new Regex(@"\[\[(?<text>[^\[\]\n]+?)\]\]");
        private static readonly Regex Emphasis = new Regex(@"(?m)^[ \t]*##[ \t]*");

        /// <summary>Highlights in rich text that both TextMeshPro and IMGUI draw.</summary>
        public static string ToRich(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return Highlight.Replace(Emphasis.Replace(text, string.Empty),
                "<color=" + HighlightColor + "><b>${text}</b></color>");
        }

        /// <summary>The words alone, without any markup.</summary>
        public static string Plain(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return Highlight.Replace(Emphasis.Replace(text, string.Empty), "${text}");
        }

        /// <summary>True for a line starting with ##; <paramref name="rest"/> is the line without it.</summary>
        public static bool IsEmphasis(string line, out string rest)
        {
            rest = line;
            if (string.IsNullOrEmpty(line)) return false;
            string trimmed = line.TrimStart(' ', '\t');
            if (!trimmed.StartsWith(EmphasisPrefix)) return false;
            rest = trimmed.Substring(EmphasisPrefix.Length).TrimStart(' ', '\t');
            return true;
        }
    }
}
