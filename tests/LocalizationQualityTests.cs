using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Aiursoft.Tracer.Tests;

[TestClass]
public class LocalizationQualityTests
{
    private static readonly Regex PlaceholderRegex = new(@"\{\d+(?::[^}]*)?\}", RegexOptions.Compiled);
    private static readonly Regex HtmlTagRegex = new(@"</?(?:a|b|br|code|div|em|i|li|ol|p|small|span|strong|ul)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex CjkRegex = new(@"[\u4e00-\u9fff]", RegexOptions.Compiled);
    private static readonly Regex HangulRegex = new(@"[\uac00-\ud7af]", RegexOptions.Compiled);
    private static readonly Regex CyrillicRegex = new(@"[\u0400-\u04ff]", RegexOptions.Compiled);
    private static readonly Regex ArabicRegex = new(@"[\u0600-\u06ff]", RegexOptions.Compiled);
    private static readonly Regex ThaiRegex = new(@"[\u0e00-\u0e7f]", RegexOptions.Compiled);
    private static readonly Regex DevanagariRegex = new(@"[\u0900-\u097f]", RegexOptions.Compiled);
    private static readonly Regex CantoneseColloquialRegex = new(@"(?:[嘅佢喺啲咁咗嗰唔嘢噃嚟㗎喎攞畀睇]|(?<![關聯])係(?![數統]))", RegexOptions.Compiled);
    private static readonly Regex EscapeSeqRegex = new(@"\\[nrt]", RegexOptions.Compiled);

    private static readonly HashSet<char> SimplifiedOnlyForTraditional = new(
        "个为书买乱产亲亿仅从仓仪们价众优伙会伟传伤伦伪体余佣侦侧侨俩俭债倾假偿储儿兑党兰关兴养兽内冈册写军农冲决况冻净凄凉凌减凑凤凭凯击凿划刘则刚创删剂剑剥剧劝办务动励劲劳势勋医华协单卖卢卫厂厅历厉压厌厕厢厦厨县参双发变叙叠叶号吓吗听启吴哑哗唤啊啥啦喂喊喧丧乔喷嗅噪严团园围国图圆圣场坏块坚坛坝坞坟坠垒垦垫垮墙壮声壳壶处备复够头夸夹夺奋奖奥妇妈娇娱乐婴婶孙学宁宝实宠审宪宽宾寝对寻导寿将尔尘尝尧尴尽层届屉属屡岁岂岛岩岭崭币帅师帐帘带帮帽广庄庆库应底店庞废开弃张弥弯弹强归录彻征御忆态怀总恋恳恶恼悦悬惨惩惫惬惭惮惯懒戏战户扑执扫扬扰扶抢报担拟拥拦拧拨择挤挥挪损换据摆摇摊摔撑撒撞扩摄");

    private static string GetResourcesDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Aiursoft.Tracer", "Resources");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate src/Aiursoft.Tracer/Resources directory.");
    }

    private static string GetViewsDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Aiursoft.Tracer", "Views");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate src/Aiursoft.Tracer/Views directory.");
    }

    private static string GetLocale(string filePath)
    {
        var name = Path.GetFileName(filePath);
        var parts = name.Split('.');
        return parts.Length >= 3 ? parts[^2] : "default";
    }

    private static IEnumerable<(string RelPath, string Locale, string Key, string Value)> EnumerateAllResxEntries()
    {
        var resDir = GetResourcesDirectory();
        foreach (var file in Directory.EnumerateFiles(resDir, "*.resx", SearchOption.AllDirectories)
                     .OrderBy(x => x, StringComparer.Ordinal))
        {
            var rel = Path.GetRelativePath(resDir, file).Replace('\\', '/');
            var locale = GetLocale(file);
            var doc = XDocument.Load(file);
            foreach (var data in doc.Descendants("data"))
            {
                var key = data.Attribute("name")?.Value ?? string.Empty;
                var val = data.Element("value")?.Value ?? string.Empty;
                yield return (rel, locale, key, val);
            }
        }
    }

    [TestMethod]
    public void AllResxFilesAreValidXmlAndNonEmpty()
    {
        var errors = new List<string>();
        foreach (var (rel, locale, key, val) in EnumerateAllResxEntries())
        {
            if (string.IsNullOrWhiteSpace(val))
            {
                errors.Add($"{rel} [{locale}]: Empty value for '{key}'");
            }
        }
        Assert.IsEmpty(errors, "Empty .resx values found:\n" + string.Join("\n", errors));
    }

    [TestMethod]
    public void AllResxFilesPreserveFormatPlaceholders()
    {
        var errors = new List<string>();
        foreach (var (rel, locale, key, val) in EnumerateAllResxEntries())
        {
            var expected = PlaceholderRegex.Matches(key).Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var actual = PlaceholderRegex.Matches(val).Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (!expected.SequenceEqual(actual))
            {
                errors.Add($"{rel} [{locale}]: Placeholder mismatch in '{key}' => '{val}' (expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}])");
            }
        }
        Assert.IsEmpty(errors, "Placeholder mismatches found:\n" + string.Join("\n", errors));
    }

    [TestMethod]
    public void AllResxFilesPreserveHtmlTags()
    {
        var errors = new List<string>();
        foreach (var (rel, locale, key, val) in EnumerateAllResxEntries())
        {
            var expected = HtmlTagRegex.Matches(key).Select(m => m.Value.ToLowerInvariant())
                .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var actual = HtmlTagRegex.Matches(val).Select(m => m.Value.ToLowerInvariant())
                .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());

            var allTags = expected.Keys.Union(actual.Keys, StringComparer.Ordinal);
            foreach (var tag in allTags)
            {
                var expCount = expected.GetValueOrDefault(tag, 0);
                var actCount = actual.GetValueOrDefault(tag, 0);
                if (expCount != actCount)
                {
                    errors.Add($"{rel} [{locale}]: HTML tag '{tag}' count mismatch in '{key}' => '{val}'");
                }
            }
        }
        Assert.IsEmpty(errors, "HTML tag mismatches found:\n" + string.Join("\n", errors));
    }

    [TestMethod]
    public void AllResxFilesHaveNoCrossScriptLeaks()
    {
        var errors = new List<string>();
        foreach (var (rel, locale, key, val) in EnumerateAllResxEntries())
        {
            var isCjk = locale is "zh-CN" or "zh-TW" or "zh-HK" or "ja-JP";
            if (!isCjk && CjkRegex.IsMatch(val))
            {
                errors.Add($"{rel} [{locale}]: CJK leak in '{key}' => '{val}'");
            }
            if (locale != "ko-KR" && HangulRegex.IsMatch(val))
            {
                errors.Add($"{rel} [{locale}]: Hangul leak in '{key}' => '{val}'");
            }
            if (locale is not ("ru-RU" or "uk-UA") && CyrillicRegex.IsMatch(val))
            {
                errors.Add($"{rel} [{locale}]: Cyrillic leak in '{key}' => '{val}'");
            }
            if (locale != "ar-SA" && ArabicRegex.IsMatch(val))
            {
                errors.Add($"{rel} [{locale}]: Arabic leak in '{key}' => '{val}'");
            }
            if (locale != "th-TH" && ThaiRegex.IsMatch(val))
            {
                errors.Add($"{rel} [{locale}]: Thai leak in '{key}' => '{val}'");
            }
            if (locale != "hi-IN" && DevanagariRegex.IsMatch(val))
            {
                errors.Add($"{rel} [{locale}]: Devanagari leak in '{key}' => '{val}'");
            }
            if (locale is "zh-TW" or "zh-HK" && val.Any(c => SimplifiedOnlyForTraditional.Contains(c)))
            {
                errors.Add($"{rel} [{locale}]: Simplified Chinese character in '{key}' => '{val}'");
            }
        }
        Assert.IsEmpty(errors, "Cross-script leaks found:\n" + string.Join("\n", errors));
    }

    [TestMethod]
    public void AllResxFilesHaveNoIntraWordMixedScriptCorruption()
    {
        var errors = new List<string>();
        foreach (var (rel, locale, key, val) in EnumerateAllResxEntries())
        {
            if (locale is not ("ru-RU" or "uk-UA" or "el-GR" or "ar-SA" or "th-TH" or "hi-IN"))
            {
                continue;
            }
            var cleaned = EscapeSeqRegex.Replace(val, " ");
            foreach (Match m in Regex.Matches(cleaned, @"[^\s<>""'/=,;:()\[\]{}،؟।]+"))
            {
                var tok = m.Value;
                if (tok.Contains('-') || tok.Contains('.') || tok.Contains('_'))
                {
                    continue;
                }
                if (locale == "ar-SA" && Regex.IsMatch(tok, @"^[وبلكف][A-Za-z0-9]+$"))
                {
                    continue;
                }
                var hasLatin = tok.Any(c => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'));
                var hasNonLatin = tok.Any(c =>
                    (c >= '\u0370' && c <= '\u03ff') ||
                    (c >= '\u0400' && c <= '\u04ff') ||
                    (c >= '\u0600' && c <= '\u06ff') ||
                    (c >= '\u0900' && c <= '\u097f') ||
                    (c >= '\u0e00' && c <= '\u0e7f'));
                if (hasLatin && hasNonLatin)
                {
                    errors.Add($"{rel} [{locale}]: Mixed-script token '{tok}' in '{key}' => '{val}'");
                    break;
                }
            }
        }
        Assert.IsEmpty(errors, "Intra-word mixed-script corruptions found:\n" + string.Join("\n", errors));
    }

    [TestMethod]
    public void AllResxFilesRespectForbiddenTranslationPatterns()
    {
        var errors = new List<string>();
        foreach (var (rel, locale, key, val) in EnumerateAllResxEntries())
        {
            if (locale == "zh-HK" && CantoneseColloquialRegex.IsMatch(val))
            {
                errors.Add($"{rel} [{locale}]: Colloquial Cantonese is not allowed in formal zh-HK UI copy in '{key}' => '{val}'");
            }
            if (val.Contains("The user wants to translate", StringComparison.OrdinalIgnoreCase)
                || val.Contains("Thinking Process", StringComparison.OrdinalIgnoreCase)
                || val.Length > Math.Max(400, key.Length * 6))
            {
                errors.Add($"{rel} [{locale}]: Possible LLM chain-of-thought leak in '{key}' (len={val.Length})");
            }
        }
        Assert.IsEmpty(errors, "Forbidden translation patterns found:\n" + string.Join("\n", errors));
    }

    [TestMethod]
    public void AllRazorViewsDoNotShadowViewLocalizer()
    {
        var viewsDir = GetViewsDirectory();
        var errors = new List<string>();
        foreach (var file in Directory.EnumerateFiles(viewsDir, "*.cshtml", SearchOption.AllDirectories)
                     .OrderBy(x => x, StringComparer.Ordinal))
        {
            var rel = Path.GetRelativePath(viewsDir, file).Replace('\\', '/');
            if (rel.Equals("_ViewImports.cshtml", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var content = File.ReadAllText(file);
            if (Regex.IsMatch(content, @"@inject\s+IViewLocalizer\b"))
            {
                errors.Add($"{rel}: Shadows global IViewLocalizer from _ViewImports.cshtml");
            }
        }
        Assert.IsEmpty(errors, "Razor views shadowing IViewLocalizer found:\n" + string.Join("\n", errors));
    }
}
