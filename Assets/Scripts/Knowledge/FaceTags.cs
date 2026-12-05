using System.Text.RegularExpressions;

namespace MysteryGame.Knowledge
{
    /// <summary>
    /// Face tags in authored text: [Stelle:cry] or [:shock]. Dialogue lines
    /// apply a leading tag themselves; text shown, logged or remembered as one
    /// block (evidence reactions, chat replies) must lose every tag and keep
    /// only the face. Ids start with a letter, so a time such as [3:01] stays.
    /// </summary>
    public static class FaceTags
    {
        private static readonly Regex Tag =
            new Regex(@"\[(?:[A-Za-z_][A-Za-z0-9_]*)?:(?<emo>[A-Za-z_][A-Za-z0-9_]*)\]\s*");

        public static string Remove(string text, out string emotion)
        {
            emotion = null;
            if (string.IsNullOrEmpty(text)) return string.Empty;
            Match first = Tag.Match(text);
            if (!first.Success) return text;
            emotion = first.Groups["emo"].Value;
            return Tag.Replace(text, string.Empty);
        }
    }
}
