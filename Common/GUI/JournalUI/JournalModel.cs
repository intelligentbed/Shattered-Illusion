using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace ShatteredIllusion.Common.GUI.JournalUI
{
    // Adding content doesn't need anything in this file. Chapters, pages and locks go in JournalContent.cs and the text goes in the hjson.

    // Automatic unlocks get checked a few times a second. Unlocks are saved per player and never re-lock on their own.
    public sealed class JournalUnlock
    {
        public string Id { get; }

        // Null for manual unlocks, which only open when you call JournalPlayer.Local.Unlock(id).
        internal Func<Player, bool> Condition { get; }

        public bool IsManual => Condition == null;

        internal JournalUnlock(string id, Func<Player, bool> condition)
        {
            Id = id;
            Condition = condition;
        }
    }

    public sealed class JournalChapter
    {
        public string Id { get; internal set; }
        internal JournalUnlock[] Locks = Array.Empty<JournalUnlock>();
        internal readonly List<JournalPage> PageList = new List<JournalPage>();
        internal bool StartOnLeft;

        public int FirstPageIndex { get; internal set; }

        public IReadOnlyList<JournalPage> Pages => PageList;
    }

    public sealed class JournalPage
    {
        public string Id { get; internal set; }
        public JournalChapter Chapter { get; internal set; }

        public int Index { get; internal set; }

        // Blank filler page so a chapter can start on the left.
        public bool IsPadding { get; internal set; }

        // The chapter's locks plus the page's own. Empty means always open.
        internal JournalUnlock[] Locks = Array.Empty<JournalUnlock>();

        // Used as the save key for the "already revealed" state.
        public string Key => IsPadding ? null : Chapter.Id + "." + Id;

        public bool IsFirstInChapter => !IsPadding && Chapter.PageList.Count > 0 && Chapter.PageList[0] == this;
    }

    public sealed class JournalBuilder
    {
        internal readonly List<JournalChapter> Chapters = new List<JournalChapter>();
        internal readonly Dictionary<string, JournalUnlock> Unlocks = new Dictionary<string, JournalUnlock>();

        public JournalUnlock Unlock(string id) => Register(id, null);

        public JournalUnlock Unlock(string id, Func<Player, bool> condition) => Register(id, condition ?? throw new ArgumentNullException(nameof(condition)));

        public ChapterBuilder Chapter(string id) => AddChapter(id, null);
        public ChapterBuilder Chapter(string id, JournalUnlock lockedBy) => AddChapter(id, lockedBy);
        public ChapterBuilder Chapter(string id, Func<Player, bool> lockedUntil) => AddChapter(id, Register("Chapter." + id, lockedUntil));

        internal JournalUnlock Register(string id, Func<Player, bool> condition)
        {
            if (Unlocks.TryGetValue(id, out JournalUnlock existing))
            {
                Warn($"Unlock id '{id}' was declared twice; the first declaration is used.");
                return existing;
            }

            JournalUnlock unlock = new JournalUnlock(id, condition);
            Unlocks[id] = unlock;
            return unlock;
        }

        private ChapterBuilder AddChapter(string id, JournalUnlock lockedBy)
        {
            if (Chapters.Any(c => c.Id == id))
            {
                Warn($"Chapter id '{id}' was declared twice; the second declaration is ignored.");
                return new ChapterBuilder(this, new JournalChapter { Id = id });   // detached so the duplicate gets thrown away
            }

            JournalChapter chapter = new JournalChapter { Id = id };
            if (lockedBy != null)
            {
                chapter.Locks = new[] { lockedBy };
            }

            Chapters.Add(chapter);
            return new ChapterBuilder(this, chapter);
        }

        internal static void Warn(string message)
        {
            ModContent.GetInstance<ShatteredIllusion>()?.Logger.Warn("[Journal] " + message);
        }
    }

    public sealed class ChapterBuilder
    {
        private readonly JournalBuilder _owner;
        private readonly JournalChapter _chapter;

        internal ChapterBuilder(JournalBuilder owner, JournalChapter chapter)
        {
            _owner = owner;
            _chapter = chapter;
        }

        public ChapterBuilder Page(string id) => AddPage(id, null);

        public ChapterBuilder Page(string id, JournalUnlock lockedBy) => AddPage(id, lockedBy);

        public ChapterBuilder Page(string id, Func<Player, bool> lockedUntil)
            => AddPage(id, _owner.Register(_chapter.Id + "." + id, lockedUntil));

        // Adds a blank page first if the chapter would otherwise start on the right.
        public ChapterBuilder StartOnLeft()
        {
            _chapter.StartOnLeft = true;
            return this;
        }

        private ChapterBuilder AddPage(string id, JournalUnlock lockedBy)
        {
            if (_chapter.PageList.Any(p => p.Id == id))
            {
                JournalBuilder.Warn($"Page '{_chapter.Id}.{id}' was declared twice; the second declaration is ignored.");
                return this;
            }

            _chapter.PageList.Add(new JournalPage
            {
                Id = id,
                Chapter = _chapter,
                Locks = lockedBy == null ? _chapter.Locks : _chapter.Locks.Append(lockedBy).ToArray(),
            });
            return this;
        }
    }

    internal static class JournalRegistry
    {
        public static JournalChapter[] Chapters { get; private set; } = Array.Empty<JournalChapter>();
        public static JournalPage[] Pages { get; private set; } = Array.Empty<JournalPage>();
        public static Dictionary<string, JournalUnlock> Unlocks { get; private set; } = new Dictionary<string, JournalUnlock>();

        public static void Build()
        {
            JournalBuilder builder = new JournalBuilder();
            JournalContent.Define(builder);

            List<JournalPage> flat = new List<JournalPage>();
            List<JournalChapter> chapters = new List<JournalChapter>();

            foreach (JournalChapter chapter in builder.Chapters)
            {
                if (chapter.PageList.Count == 0)
                {
                    JournalBuilder.Warn($"Chapter '{chapter.Id}' has no pages and was skipped.");
                    continue;
                }

                if (chapter.StartOnLeft && flat.Count % 2 == 1)
                {
                    flat.Add(new JournalPage { Id = "~pad", Chapter = chapter, IsPadding = true, Index = flat.Count });
                }

                chapter.FirstPageIndex = flat.Count;
                foreach (JournalPage page in chapter.PageList)
                {
                    page.Index = flat.Count;
                    flat.Add(page);
                }
                chapters.Add(chapter);
            }

            Chapters = chapters.ToArray();
            Pages = flat.ToArray();
            Unlocks = builder.Unlocks;
        }

        public static void Clear()
        {
            Chapters = Array.Empty<JournalChapter>();
            Pages = Array.Empty<JournalPage>();
            Unlocks = new Dictionary<string, JournalUnlock>();
        }

        // Used by the "Journal updated" toast.
        public static IEnumerable<JournalChapter> ChaptersUsing(string unlockId)
        {
            return Chapters.Where(c => c.PageList.Any(p => p.Locks.Any(l => l.Id == unlockId)));
        }
    }

    internal readonly struct BodyParagraph
    {
        public readonly string Text;
        // Set when the paragraph starts with [[UnlockId]], null otherwise.
        public readonly string GateId;

        public BodyParagraph(string text, string gateId)
        {
            Text = text;
            GateId = gateId;
        }
    }

    internal static class JournalText
    {
        public const string Root = "Mods.ShatteredIllusion.Journal";

        private static readonly Regex GateRegex = new Regex(@"^\s*\[\[\s*([A-Za-z0-9_.\-]+)\s*\]\]\s?(.*)$", RegexOptions.Compiled);
        private static readonly Dictionary<JournalPage, BodyParagraph[]> BodyCache = new Dictionary<JournalPage, BodyParagraph[]>();
        private static string _cacheCulture;

        // Changes with the language, so text caches know when to throw themselves out.
        public static string CultureStamp => Language.ActiveCulture?.Name ?? string.Empty;

        private static void EnsureFreshCache()
        {
            string culture = CultureStamp;
            if (culture != _cacheCulture)
            {
                _cacheCulture = culture;
                BodyCache.Clear();
            }
        }

        public static string Ui(string key) => Language.GetTextValue($"{Root}.UI.{key}");

        public static string Ui(string key, params object[] args) => Language.GetTextValue($"{Root}.UI.{key}", args);

        public static string ChapterTitle(JournalChapter chapter) => Language.GetTextValue($"{Root}.Chapters.{chapter.Id}.Title");

        private static string PageBase(JournalPage page) => $"{Root}.Chapters.{page.Chapter.Id}.Pages.{page.Id}";

        // Null when the page has no title of its own, in which case Heading falls back to the chapter title.
        public static string PageTitle(JournalPage page)
        {
            string key = PageBase(page) + ".Title";
            return Language.Exists(key) ? Language.GetTextValue(key) : null;
        }

        public static string Heading(JournalPage page)
        {
            string title = PageTitle(page);
            if (title != null)
            {
                return title;
            }

            string chapterTitle = ChapterTitle(page.Chapter);
            return page.IsFirstInChapter ? chapterTitle : Ui("Continued", chapterTitle);
        }

        // Splits the body into paragraphs and strips off any [[UnlockId]] prefix.
        public static BodyParagraph[] Body(JournalPage page)
        {
            EnsureFreshCache();
            if (BodyCache.TryGetValue(page, out BodyParagraph[] cached))
            {
                return cached;
            }

            string raw = Language.GetTextValue(PageBase(page) + ".Body").Replace("\r", string.Empty).Trim('\n');
            string[] paragraphs = raw.Split('\n');
            BodyParagraph[] result = new BodyParagraph[paragraphs.Length];

            for (int i = 0; i < paragraphs.Length; i++)
            {
                Match match = GateRegex.Match(paragraphs[i]);
                result[i] = match.Success
                    ? new BodyParagraph(match.Groups[2].Value, match.Groups[1].Value)
                    : new BodyParagraph(paragraphs[i], null);
            }

            BodyCache[page] = result;
            return result;
        }

        public static string LockedHint(JournalPage page)
        {
            string key = PageBase(page) + ".LockedHint";
            if (Language.Exists(key))
            {
                return Language.GetTextValue(key);
            }

            // Goes through the locks newest first, since the last one added is the most specific.
            for (int i = page.Locks.Length - 1; i >= 0; i--)
            {
                string hint = HintFor(page.Locks[i].Id);
                if (hint != null)
                {
                    return hint;
                }
            }

            return Ui("DefaultHint");
        }

        public static string HintFor(string unlockId)
        {
            string key = $"{Root}.Unlocks.{unlockId}.Hint";
            return Language.Exists(key) ? Language.GetTextValue(key) : null;
        }
    }
}
