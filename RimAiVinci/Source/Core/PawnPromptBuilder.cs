using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    public enum ArtStyle
    {
        Standard,
        Realistic,
        Miyazaki,
        Chibi,
        Storyteller,
        EasternInk,
        DarkGothic,
        CharacterSheet,
        Custom,
        BustPortrait
    }

    public class PromptOptions
    {
        public ArtStyle style = ArtStyle.Standard;
        public bool isImg2ImgMode = false;
        public string extraPrompt = "";
        public string negativePrompt = "";

        /// <summary>状态表情编辑模式：只输出编辑前缀+短表情句，不拼角色属性等长文本</summary>
        public PortraitState? editState = null;

        public bool forceFullBody = false;
        public bool useCinematicLighting = false;

        public bool readAge = true;
        public bool readBodyType = true;
        public bool readApparel = true;
        public bool readHairStyle = true;
        public bool readHairColor = true;
        public bool readTraits = true;
        public bool readBackground = false;
        public bool readRace = true;
        public bool readGender = true;
        public bool readWeapon = true;
        public bool readHealth = true;
        public bool readQuality = true;
        public bool readSkinColor = true;
        public bool readEyeColor = true;
        public bool readRimTalkPersona = false;

        /// <summary>自然语言模式（Qwen/Flux/T5/LLM 系编码器）：跳过 (x:权重) 语法</summary>
        public bool naturalLanguageMode = false;

        /// <summary>
        /// 切换文生图/图生图模式时，自动应用最适合该模式的默认勾选项：
        /// 图生图底图已包含真实服装、颜色、发型和肤色，默认关闭这些文字项避免与底图冲突。
        /// </summary>
        public void ApplyModeDefaults(bool img2Img)
        {
            isImg2ImgMode = img2Img;
            if (style == ArtStyle.Custom) return;
            if (style == ArtStyle.BustPortrait) { ApplyBustDefaults(img2Img); return; }

            if (img2Img)
            {
                readRace = true;
                readAge = true;
                readGender = true;
                readTraits = false;
                readHealth = false;
                readApparel = false;
                readQuality = false;
                readSkinColor = false;
                readEyeColor = false;
                readHairStyle = false;
                readHairColor = false;
                readBodyType = false;
                readWeapon = false;
                readBackground = false;
                readRimTalkPersona = false;
            }
            else
            {
                readRace = true;
                readAge = true;
                readGender = true;
                readTraits = true;
                readHealth = true;
                readApparel = true;
                readQuality = true;
                readSkinColor = true;
                readEyeColor = true;
                readHairStyle = true;
                readHairColor = true;
                readBodyType = true;
                readWeapon = true;
                readBackground = false;
                readRimTalkPersona = false;
            }
        }

        /// <summary>
        /// 半身肖像专属默认勾选：只保留对半身画面有用的项。
        /// 特质里的表情/姿势词、体型里的肥胖描述、背景主题、人格长文与电影光影都会干扰胸像构图或表情，默认关闭。
        /// 图生图已有参考图，只保留种族与年龄补充。
        /// </summary>
        public void ApplyBustDefaults(bool img2Img)
        {
            isImg2ImgMode = img2Img;
            readRace = true;
            readAge = true;
            readGender = true;
            readSkinColor = !img2Img;
            readEyeColor = !img2Img;
            readHairStyle = !img2Img;
            readHairColor = !img2Img;
            readApparel = !img2Img;
            readQuality = !img2Img;
            readHealth = !img2Img;
            readTraits = false;
            readBodyType = false;
            readWeapon = false;
            readBackground = false;
            readRimTalkPersona = false;
            forceFullBody = false;
            useCinematicLighting = false;
        }
    }

    /// <summary>
    /// 生成期上下文：传递种族防变异负面词到各 API 客户端。
    /// 生成请求发出后自动失效（OneShot 语义）。
    /// </summary>
    public static class PromptContext
    {
        public static string RaceNegative;
        public static string UserNegative = "";
        public static string StyleNegative = "";
        public static bool IsCharacterSheet = false;

        /// <summary>全局单角色单视角无文字负面块（所有非设定图风格生效）</summary>
        public const string SoloNegative = "multiple characters, duplicate, twins, multiple views, turnaround, character sheet, reference sheet, split screen, panel grid, collage, text, letters, words, watermark, signature, caption, label, UI, checkbox, border, frame";

        /// <summary>半身肖像专属负面词：压住全身构图，只保留头肩上胸</summary>
        public const string BustNegative = "full body, full-length figure, legs, feet, knees, thighs, standing full-length shot, wide shot, distant view, small figure in frame";

        /// <summary>设置本次生成的种族负面词与防像素/防无手脚棋子负面词（创作窗在发起生成前调用）</summary>
        public static void Begin(Pawn pawn, string userNegative = null, bool isCharacterSheet = false, bool isBustPortrait = false)
        {
            UserNegative = userNegative ?? "";
            IsCharacterSheet = isCharacterSheet;
            StyleNegative = isBustPortrait && !isCharacterSheet ? BustNegative : "";
            // 半身像本就不画腿和下身，不能再用 legless / floating torso 迫使模型把全身画出来
            string spriteNeg = isBustPortrait
                ? "pixel art, game sprite, pawn token"
                : "pixel art, game sprite, armless, legless, floating torso, pawn token";
            RaceNegative = spriteNeg;
            try
            {
                string custom = CustomRacePromptStore.GetCustom(pawn);
                if (!string.IsNullOrEmpty(custom))
                {
                    return;
                }
                string raceNeg = RaceDescriptionMapper.GetRaceNegative(pawn);
                if (!string.IsNullOrEmpty(raceNeg))
                {
                    RaceNegative = spriteNeg + ", " + raceNeg;
                }
            }
            catch { }
        }

        /// <summary>把固定底neg、种族neg、风格neg、单人护栏neg与玩家负面词合并为完整负面提示词</summary>
        public static string BuildNegative(string baseNeg)
        {
            StringBuilder sb = new StringBuilder();
            AppendNeg(sb, baseNeg);
            AppendNeg(sb, RaceNegative);
            AppendNeg(sb, StyleNegative);
            if (!IsCharacterSheet) AppendNeg(sb, SoloNegative);
            AppendNeg(sb, UserNegative);
            return sb.ToString();
        }

        private static void AppendNeg(StringBuilder sb, string part)
        {
            if (string.IsNullOrWhiteSpace(part)) return;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(part.Trim());
        }

        /// <summary>无 negative 字段的通道：把玩家负面词拼成简短 avoid 句追加到正向提示词</summary>
        public static string AvoidSuffix()
        {
            if (string.IsNullOrWhiteSpace(UserNegative)) return "";
            return ", avoid: " + UserNegative.Trim();
        }
    }

    /// <summary>
    /// RimTalk 软联动读取器：无硬依赖读取角色在 RimTalk 中的人格（Personality）设定。
    /// </summary>
    public static class RimTalkPersonaReader
    {
        private static bool? _rimTalkInstalled;
        private static MethodInfo _getPersonalityMethod;
        private static bool _methodSearched;

        public static bool IsRimTalkInstalled
        {
            get
            {
                if (_rimTalkInstalled.HasValue) return _rimTalkInstalled.Value;
                try
                {
                    _rimTalkInstalled = DefDatabase<HediffDef>.GetNamedSilentFail("RimTalk_PersonaData") != null;
                }
                catch
                {
                    _rimTalkInstalled = false;
                }
                return _rimTalkInstalled.Value;
            }
        }

        public static string GetPersonaText(Pawn pawn)
        {
            if (pawn == null || !IsRimTalkInstalled) return "";
            try
            {
                // 1. 优先直接从 Pawn 已有的 RimTalk_PersonaData Hediff 反射读取 Personality 字段
                HediffDef personaDef = DefDatabase<HediffDef>.GetNamedSilentFail("RimTalk_PersonaData");
                if (personaDef != null && pawn.health?.hediffSet != null)
                {
                    Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(personaDef, false);
                    if (hediff != null)
                    {
                        FieldInfo fi = hediff.GetType().GetField("Personality", BindingFlags.Public | BindingFlags.Instance);
                        if (fi != null)
                        {
                            string val = fi.GetValue(hediff) as string;
                            if (!string.IsNullOrWhiteSpace(val)) return CleanPersonaText(val);
                        }
                    }
                }

                // 2. 若小人尚未触发过初始化，尝试调用 RimTalk.Data.PersonaService.GetPersonality(pawn)
                if (!_methodSearched)
                {
                    _methodSearched = true;
                    foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name == "RimTalk")
                        {
                            Type svcType = asm.GetType("RimTalk.Data.PersonaService");
                            if (svcType != null)
                            {
                                _getPersonalityMethod = svcType.GetMethod("GetPersonality", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(Pawn) }, null);
                            }
                            break;
                        }
                    }
                }

                if (_getPersonalityMethod != null)
                {
                    string val = _getPersonalityMethod.Invoke(null, new object[] { pawn }) as string;
                    if (!string.IsNullOrWhiteSpace(val)) return CleanPersonaText(val);
                }
            }
            catch { }
            return "";
        }

        private static string CleanPersonaText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string clean = raw.Replace("\r", " ").Replace("\n", " ").Trim();
            clean = Regex.Replace(clean, @"\s+", " ");
            // RimTalk 人格通常在 300~500 字左右，保留最高 600 字符并在句号边界温和收尾，避免腰斩设定
            const int maxLen = 600;
            if (clean.Length > maxLen)
            {
                clean = clean.Substring(0, maxLen);
                int lastStop = Math.Max(
                    Math.Max(clean.LastIndexOf('。'), clean.LastIndexOf('.')),
                    Math.Max(clean.LastIndexOf('；'), clean.LastIndexOf(';')));
                if (lastStop > maxLen / 2)
                {
                    clean = clean.Substring(0, lastStop + 1);
                }
            }
            return clean.Trim();
        }
    }

    public static class PawnPromptBuilder
    {
        private static readonly string[] VisualKeywords = new string[]
        {
            "ear", "tail", "wing", "horn", "skin", "hair", "fur", "eye", "face",
            "body", "scale", "feather", "glowing", "arm", "leg", "humanoid", "antenna",
            "feature", "appearance", "look"
        };

        public const string SoloGuardNl = "One single character alone in one clear view, natural composition with comfortable framing and breathing room around the figure.";
        public const string SoloGuardNlEnd = "One single character alone, single clear view, natural composition.";
        public const string SoloGuardTag = "single character, solo, one figure, one view, natural composition";
        public const string TransparentNl = "Background: clean plain solid light neutral color backdrop, simple flat studio background, soft even light, clear silhouette.";
        public const string TransparentTag = "clean plain solid light background, simple flat backdrop";

        // 半身肖像：构图参照 Rim AI Expressive Portraits 的新版写法，明确头占约半幅、双肩与上胸可见、躯干在底边自然裁切
        private const string BustStyleTag = "polished 2d anime game character portrait, bust portrait, three-quarter view, slight turn, clean dark brown lineart, soft hand-drawn appearance, expressive line weight, restrained cel shading, muted natural colors, moderate detail";
        private const string BustTag = BustStyleTag + ", full head visible, hair ears horns and headwear inside frame, head occupies roughly half the canvas height, both shoulders and upper torso visible, upper body cropped naturally at the bottom edge, clear readable silhouette";
        private const string BustNlTxt = "Create a square, cropped three-quarter-view bust portrait of one single RimWorld colonist. Keep the entire head, hair, ears, horns and headwear inside the frame. The head occupies roughly half the canvas height, with both shoulders and a meaningful portion of the upper torso visible. Turn the face slightly rather than using a perfectly symmetrical front view, and crop the torso naturally at the bottom edge. Style: restrained hand-drawn anime-inspired game portrait style with expressive line weight, clean dark brown lineart, soft hand-drawn appearance, simple cel shading, muted natural colors and moderate detail; clear readable silhouette at small UI sizes.";
        private const string BustNlI2i = "Create a square, cropped three-quarter-view bust portrait using the supplied character reference as the authority for the character's identity and design. Preserve the actual hair shape and color, face, ears or other species features, outfit layers, colors, trim and accessories. Reinterpret the small full-body character sprite as a proper illustrated bust portrait; do not preserve its tiny full-body scale, pixel-like simplification or original framing. Keep the entire head, hair, ears, horns and headwear inside the frame. The head occupies roughly half the canvas height, with both shoulders and a meaningful portion of the upper torso visible. Turn the face slightly and crop the torso naturally at the bottom edge; do not draw the legs or feet. Style: restrained hand-drawn anime-inspired game portrait style with expressive line weight, clean dark brown lineart, soft hand-drawn appearance, simple cel shading, muted natural colors and moderate detail; clear readable silhouette at small UI sizes.";
        private const string BustBgNl = "Background: a simple, roughly uniform flat single-color light neutral backdrop, perfectly even; no scenery, objects, shading, gradient, text, border or decorative elements; shading confined to the character only.";
        private const string BustBgTag = "uniform flat single solid light neutral background, perfectly even, no scenery, no background shading, no gradient, no text, no border";

        public static string BuildPromptFromPawn(Pawn pawn, PromptOptions opt)
        {
            string safeExtra = SanitizePrompt(opt.extraPrompt);
            if (pawn == null) return "A mysterious figure";

            // 状态表情编辑：只发编辑前缀+短表情句，不拼属性/天赋/人格等长文本
            if (opt.editState.HasValue)
            {
                string expr = PortraitStateHelper.GetStatePromptFragment(opt.editState.Value);
                if (!string.IsNullOrEmpty(safeExtra)) expr += ", " + safeExtra;
                return FinalizePrompt(PortraitStateHelper.ExpressionEditPrefix + " Facial expression: " + expr + ".", false);
            }

            bool nl = opt.naturalLanguageMode;

            if (pawn.story == null)
            {
                string raceLabel = pawn.def?.label ?? "creature";
                string pawnGender = pawn.gender != Gender.None ? pawn.gender.ToString() : "";
                string age = GetAgeDescription(pawn);
                return FinalizePrompt($"{(nl ? SoloGuardNl : SoloGuardTag + ",")} {safeExtra} {pawnGender} {raceLabel}, {age}, RimWorld style, digital art, {SoloGuardNlEnd}", false);
            }

            if (opt.style == ArtStyle.CharacterSheet)
                return FinalizePrompt(BuildCharacterSheetPrompt(pawn, opt), true);

            StringBuilder sb = new StringBuilder();

            // 半身肖像自带构图与单人约束，不再套用带“画面留白”的通用单人护栏，避免人物被拉远成全身
            bool isBust = opt.style == ArtStyle.BustPortrait || (opt.style == ArtStyle.Custom && string.IsNullOrEmpty(safeExtra));

            // 0. 单角色单视角无文字护栏：开头统一约束
            if (!isBust)
            {
                if (nl) sb.Append(SoloGuardNl).Append(" ");
                else sb.Append(SoloGuardTag).Append(", ");
            }

            // 1. 风格前缀（自然语言模式下不加权重语法；禁止在正向提示词写 NOT pixel art 等反作用词）
            if (opt.style != ArtStyle.Custom)
            {
                if (opt.isImg2ImgMode)
                {
                    string breakStructure = nl
                        ? "complete humanoid body structure with detailed arms, hands and legs, natural proportions, "
                        : "(complete humanoid body structure:1.4), (detailed arms and hands:1.3), (detailed legs:1.3), ";
                    switch (opt.style)
                    {
                        case ArtStyle.Standard:
                            sb.Append($"masterpiece, best quality, anime character illustration, detailed cel shading, clean lineart, vibrant colors, expressive eyes, {breakStructure}natural pose, ");
                            break;
                        case ArtStyle.Realistic:
                            sb.Append($"photorealistic, 8k uhd, gritty sci-fi frontier portrait, realistic skin pores and fabric texture, weathered details{(nl ? ", " : ", (hyper realistic:1.3), ")}{breakStructure}dramatic shadows, ");
                            break;
                        case ArtStyle.Miyazaki:
                            sb.Append($"studio ghibli style, hayao miyazaki, 1990s cel animation, hand-painted watercolor and gouache texture, warm nostalgic palette, gentle expressive features, {breakStructure}soft colors, ");
                            break;
                        case ArtStyle.Chibi:
                            sb.Append($"chibi style, super deformed, 2 heads tall, cute adorable proportions, big expressive sparkling eyes, clean thick lineart, soft vibrant colors{(nl ? ", complete chibi body with arms and legs, " : ", (cute chibi body with arms and legs:1.3), ")}");
                            break;
                        case ArtStyle.Storyteller:
                            sb.Append($"masterpiece, best quality, semi-realistic digital painting, rich painterly brushstrokes, stylized western sci-fi concept art portrait, dramatic rimworld storyteller illustration aesthetic, {breakStructure}strong chiaroscuro lighting, ");
                            break;
                        case ArtStyle.EasternInk:
                            sb.Append($"masterpiece, best quality, eastern fantasy illustration, traditional chinese ink wash and gongbi painting style, delicate brushwork, flowing robes, ethereal xianxia martial arts aesthetic, {breakStructure}poetic ink splash accents, ");
                            break;
                        case ArtStyle.DarkGothic:
                            sb.Append($"masterpiece, best quality, dark gothic fantasy illustration, heavy ink shadows, stark chiaroscuro lighting, eldritch horror atmosphere, muted desaturated palette with crimson accents, {breakStructure}ominous mood, ");
                            break;
                        case ArtStyle.BustPortrait:
                            sb.Append(nl ? BustNlI2i + " " : $"masterpiece, best quality, {BustTag}, ");
                            break;
                    }
                }
                else
                {
                    switch (opt.style)
                    {
                        case ArtStyle.Standard:
                            sb.Append("masterpiece, best quality, anime character illustration, detailed cel shading, clean lineart, vibrant colors, expressive eyes, character concept art, ");
                            break;
                        case ArtStyle.Realistic:
                            sb.Append("photorealistic, 8k uhd, gritty sci-fi frontier portrait, realistic skin pores and fabric texture, weathered details, sci-fi concept art, dramatic shadows, ");
                            break;
                        case ArtStyle.Miyazaki:
                            sb.Append("studio ghibli style, hayao miyazaki, 1990s cel animation, hand-painted watercolor and gouache texture, warm nostalgic palette, gentle expressive features, picturesque, ");
                            break;
                        case ArtStyle.Chibi:
                            sb.Append("chibi style, super deformed, 2 heads tall, cute adorable proportions, big expressive sparkling eyes, clean thick lineart, soft vibrant colors, kawaii illustration, ");
                            break;
                        case ArtStyle.Storyteller:
                            sb.Append("masterpiece, best quality, semi-realistic digital painting, rich painterly brushstrokes, stylized western sci-fi concept art portrait, dramatic rimworld storyteller illustration aesthetic, strong chiaroscuro lighting, ");
                            break;
                        case ArtStyle.EasternInk:
                            sb.Append("masterpiece, best quality, eastern fantasy illustration, traditional chinese ink wash and gongbi painting style, delicate brushwork, flowing robes, ethereal xianxia martial arts aesthetic, poetic ink splash accents, ");
                            break;
                        case ArtStyle.DarkGothic:
                            sb.Append("masterpiece, best quality, dark gothic fantasy illustration, heavy ink shadows, stark chiaroscuro lighting, eldritch horror atmosphere, muted desaturated palette with crimson accents, ominous mood, ");
                            break;
                        case ArtStyle.BustPortrait:
                            sb.Append(nl ? BustNlTxt + " " : $"masterpiece, best quality, {BustTag}, ");
                            break;
                    }
                }
            }
            else
            {
                sb.Append("masterpiece, best quality, ");
                if (string.IsNullOrEmpty(safeExtra))
                {
                    // Custom 空提示词兜底：不再只剩质量词让模型自由发挥
                    sb.Append(nl ? BustNlTxt + " " : BustTag + ", ");
                }
            }

            if (opt.forceFullBody && opt.style != ArtStyle.BustPortrait)
            {
                if (opt.style == ArtStyle.Realistic)
                    sb.Append("full body portrait, head to toe, standing, showing footwear, ");
                else if (opt.naturalLanguageMode)
                    sb.Append("full body standing portrait from head to toe, ");
                else
                    sb.Append("(full body:1.3), standing, head to toe, ");
            }

            if (opt.useCinematicLighting)
            {
                if (opt.naturalLanguageMode)
                    sb.Append("cinematic volumetric lighting, dramatic rim light, atmospheric depth, ");
                else
                    sb.Append("(cinematic lighting:1.25), volumetric light, dramatic rim lighting, ");
            }

            // 2. 性别、种族与外观（支持角色覆盖）
            PawnOverrideEntry pawnOverride = opt.style == ArtStyle.Custom ? null : PawnOverrideStore.GetForPawn(pawn);
            string appearanceOverride = pawnOverride != null ? (pawnOverride.Appearance ?? "").Trim() : "";
            string apparelOverride = pawnOverride != null ? (pawnOverride.Apparel ?? "").Trim() : "";
            bool appearanceOverrideActive = appearanceOverride.Length > 0 &&
                (opt.readRace || opt.readSkinColor || opt.readEyeColor || opt.readHairStyle || opt.readHairColor);

            if (opt.readGender && pawn.gender != Gender.None)
                sb.Append($"{pawn.gender}, ");

            if (appearanceOverrideActive)
            {
                sb.Append(appearanceOverride).Append(", ");
            }
            else
            {
                if (opt.readRace)
                {
                    // 优先级：玩家自定义 > 内置词库（按语法模式选形式）> 动态种族描述
                    string customVisuals = CustomRacePromptStore.GetCustom(pawn);
                    if (!string.IsNullOrEmpty(customVisuals))
                    {
                        if (opt.naturalLanguageMode)
                            sb.Append($"{customVisuals}, ");
                        else
                            sb.Append($"({customVisuals}:1.2), ");
                        string dynamicDesc = GetDynamicRaceDescription(pawn);
                        if (!string.IsNullOrEmpty(dynamicDesc)) sb.Append($"{dynamicDesc}, ");
                    }
                    else
                    {
                        string builtInVisuals = RaceDescriptionMapper.GetRaceVisuals(pawn, opt.naturalLanguageMode);
                        string dynamicDesc = GetDynamicRaceDescription(pawn);
                        string raceDefName = pawn.def.defName;

                        if (!string.IsNullOrEmpty(builtInVisuals))
                        {
                            if (opt.naturalLanguageMode)
                            {
                                sb.Append($"{builtInVisuals}, ");
                            }
                            else
                            {
                                string racePrefix = (raceDefName == "Human") ? "human" : $"(RimWorld {raceDefName} race:1.2)";
                                sb.Append($"{racePrefix}, ({builtInVisuals}:1.3), ");
                            }
                            if (!string.IsNullOrEmpty(dynamicDesc)) sb.Append($"{dynamicDesc}, ");
                        }
                        else
                        {
                            string racePrefix = (raceDefName == "Human") ? "human" : (opt.naturalLanguageMode ? $"{raceDefName} race" : $"(RimWorld {raceDefName} race:1.2)");
                            sb.Append($"{racePrefix}, ");
                            if (!string.IsNullOrEmpty(dynamicDesc)) sb.Append($"{dynamicDesc}, ");
                        }
                    }
                }

                // 3. 基础特征 (肤色与瞳色分别控制)
                if (opt.readSkinColor)
                    sb.Append($"{ColorLibrary.GetBestMatch(pawn.story.SkinColor, "skin")}, ");
                if (opt.readEyeColor)
                {
                    string eyeColor = GetEyeColorDescription(pawn);
                    if (!string.IsNullOrEmpty(eyeColor)) sb.Append($"{eyeColor}, ");
                }
            }

            if (opt.readAge) sb.Append($"{GetAgeDescription(pawn)}, ");
            if (opt.readBodyType)
            {
                string bodyDesc = GetBodyDescription(pawn);
                if (!string.IsNullOrEmpty(bodyDesc)) sb.Append($"{bodyDesc}, ");
            }

            if (!appearanceOverrideActive && (opt.readHairStyle || opt.readHairColor))
            {
                string colorName = ColorLibrary.GetBestMatch(pawn.story.HairColor, "hair");
                string hairStyleName = GetHairStyleDescription(pawn.story.hairDef);
                if (opt.readHairColor && opt.readHairStyle)
                    sb.Append(opt.naturalLanguageMode ? $"{colorName} hair styled as {hairStyleName}, " : $"({colorName}:1.3) {hairStyleName}, ");
                else if (opt.readHairColor)
                    sb.Append($"{colorName} hair, ");
                else
                    sb.Append($"{hairStyleName}, ");
            }

            // 4. 服装与其他
            if (opt.readApparel)
            {
                string a = !string.IsNullOrEmpty(apparelOverride)
                    ? apparelOverride
                    : GetApparelDescription(pawn, opt.readQuality, opt.isImg2ImgMode);
                if (!string.IsNullOrEmpty(a)) sb.Append($"{a}, ");
            }
            if (opt.readWeapon)
            {
                string weapon = GetWeaponDescription(pawn);
                if (!string.IsNullOrEmpty(weapon)) sb.Append($"{weapon}, ");
            }
            if (opt.readHealth)
            {
                string h = GetHealthDescription(pawn);
                if (!string.IsNullOrEmpty(h)) sb.Append($"{h}, ");
            }
            if (opt.readTraits && pawn.story.traits != null)
            {
                foreach (var t in pawn.story.traits.allTraits)
                {
                    string traitDesc = TranslateTraitToEnglish(t);
                    if (!string.IsNullOrEmpty(traitDesc)) sb.Append($"{traitDesc}, ");
                }
            }

            if (opt.readRimTalkPersona)
            {
                string persona = SanitizePrompt(RimTalkPersonaReader.GetPersonaText(pawn));
                if (!string.IsNullOrEmpty(persona))
                {
                    sb.Append($"character personality and demeanor: ({persona}), ");
                }
            }

            if (!string.IsNullOrEmpty(safeExtra)) sb.Append($"{safeExtra}, ");

            if (opt.readBackground && pawn.story.Adulthood != null)
            {
                float bgWeight = opt.forceFullBody ? 0.6f : 0.8f;
                string jobTitle = GetBackstoryTitleDescription(pawn.story.Adulthood);
                if (nl)
                    sb.Append($"background theme of a {jobTitle}, ");
                else
                    sb.Append($"(background theme: {jobTitle}:{bgWeight}), ");
            }

            // 干净纯色背景规范：读取背景主题时不注入，其余非设定图风格统一使用纯色干净背景（云端模型无透明通道，纯色底也利于去背景）
            if (!opt.readBackground)
            {
                if (isBust)
                {
                    if (nl) sb.Append(BustBgNl).Append(" ");
                    else sb.Append(BustBgTag).Append(", ");
                }
                else if (nl) sb.Append(TransparentNl).Append(" ");
                else sb.Append(TransparentTag).Append(", ");
            }

            // 结尾再强调一次单角色单视角（半身肖像由专属构图段约束）
            if (!isBust)
            {
                if (nl) sb.Append(SoloGuardNlEnd);
                else sb.Append(", ").Append(SoloGuardTag);
            }

            return FinalizePrompt(sb.ToString(), false);
        }

        private static string BuildCharacterSheetPrompt(Pawn pawn, PromptOptions opt)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("character reference sheet, anime character design concept art, complete humanoid body with arms, hands and legs.\nCore Requirements:\n- Art Style: high quality anime character sheet, clean lineart, flat cel shading, vibrant accurate colors.\n");

            PawnOverrideEntry pawnOverride = PawnOverrideStore.GetForPawn(pawn);
            string appearanceOverride = pawnOverride != null ? (pawnOverride.Appearance ?? "").Trim() : "";
            string apparelOverride = pawnOverride != null ? (pawnOverride.Apparel ?? "").Trim() : "";
            bool appearanceOverrideActive = appearanceOverride.Length > 0 &&
                (opt.readRace || opt.readSkinColor || opt.readEyeColor || opt.readHairStyle || opt.readHairColor);

            List<string> vibe = new List<string>();
            if (opt.readRace) vibe.Add(pawn.def.defName);
            if (opt.readGender && pawn.gender != Gender.None) vibe.Add(pawn.gender.ToString());
            if (opt.readAge) vibe.Add(GetAgeDescription(pawn));
            if (opt.readBodyType) { string body = GetBodyDescription(pawn); if (!string.IsNullOrEmpty(body)) vibe.Add(body); }
            if (!appearanceOverrideActive && opt.readSkinColor) vibe.Add(ColorLibrary.GetBestMatch(pawn.story.SkinColor, "skin"));
            if (vibe.Count > 0) sb.Append($"- Race & Vibe: {string.Join(", ", vibe)}. ");
            sb.Append("\n");
            if (appearanceOverrideActive) sb.Append($"- Appearance: {appearanceOverride}\n");

            if (!appearanceOverrideActive)
            {
                if (opt.readEyeColor)
                {
                    string eyeColor = GetEyeColorDescription(pawn);
                    if (!string.IsNullOrEmpty(eyeColor)) sb.Append($"- Eyes: {eyeColor}\n");
                }
                if (opt.readHairStyle || opt.readHairColor)
                {
                    string hairColor = ColorLibrary.GetBestMatch(pawn.story.HairColor, "hair");
                    string hairStyle = GetHairStyleDescription(pawn.story.hairDef);
                    if (opt.readHairColor && opt.readHairStyle) sb.Append($"- Hair: {hairColor} {hairStyle}\n");
                    else if (opt.readHairColor) sb.Append($"- Hair Color: {hairColor}\n");
                    else sb.Append($"- Hairstyle: {hairStyle}\n");
                }
            }
            if (opt.readTraits && pawn.story.traits != null && pawn.story.traits.allTraits.Count > 0)
            {
                sb.Append("Reflect traits: ");
                foreach (var t in pawn.story.traits.allTraits)
                {
                    string traitDesc = TranslateTraitToEnglish(t);
                    if (!string.IsNullOrEmpty(traitDesc)) sb.Append($"{traitDesc}, ");
                }
                sb.Append("\n");
            }

            if (opt.readRimTalkPersona)
            {
                string persona = SanitizePrompt(RimTalkPersonaReader.GetPersonaText(pawn));
                if (!string.IsNullOrEmpty(persona)) sb.Append($"- Personality & Demeanor: {persona}\n");
            }

            if (opt.readRace && !appearanceOverrideActive)
            {
                sb.Append("Key Constraints:\n");
                string customVisuals = CustomRacePromptStore.GetCustom(pawn);
                if (!string.IsNullOrEmpty(customVisuals))
                {
                    sb.Append($"- Custom Visual Tags: {customVisuals}\n");
                }
                else
                {
                    string manualVisuals = RaceDescriptionMapper.GetRaceVisuals(pawn, true);
                    string dynamicDesc = GetDynamicRaceDescription(pawn);
                    if (!string.IsNullOrEmpty(manualVisuals)) sb.Append($"- Visual Tags: {manualVisuals}\n");
                    if (!string.IsNullOrEmpty(dynamicDesc)) sb.Append($"- Lore Description: {dynamicDesc}\n");
                }
            }
            if (opt.readApparel)
            {
                string apparel = !string.IsNullOrEmpty(apparelOverride) ? apparelOverride : GetApparelDescription(pawn, false, opt.isImg2ImgMode);
                if (!string.IsNullOrEmpty(apparel)) sb.Append($"- Clothing: {apparel}\n");
            }
            if (opt.readWeapon)
            {
                string weapon = GetWeaponDescription(pawn);
                if (!string.IsNullOrEmpty(weapon)) sb.Append($"- Weapon: {weapon}\n");
            }

            sb.Append("Composition & Camera:\n- Shot: Full body standing portrait from head to toe.\n- Background: Simple clean white background.\n");
            if (opt.useCinematicLighting)
            {
                sb.Append("- Lighting: Cinematic volumetric lighting with subtle rim light.\n");
            }
            sb.Append("Action:\n- Pose: Natural standing reference pose.\n");

            string safeExtra = SanitizePrompt(opt.extraPrompt);
            if (!string.IsNullOrEmpty(safeExtra)) sb.Append($"- Extra Details: {safeExtra}\n");

            return sb.ToString();
        }

        /// <summary>最终提示词清洗：去掉中文/非 ASCII（避免模型把游戏内中文标签当文字画进图里），压缩多余标点</summary>
        private static string FinalizePrompt(string prompt, bool keepNewlines)
        {
            if (string.IsNullOrEmpty(prompt)) return "";
            // 先应用玩家词典，把中文物品、服装、武器与背景词替换成英文画面词，再做非 ASCII 清理
            prompt = PromptDictionaryStore.Apply(prompt);
            StringBuilder sb = new StringBuilder(prompt.Length);
            foreach (char c in prompt)
            {
                if (keepNewlines && (c == '\n' || c == '\r')) { sb.Append(c); continue; }
                if (c > 126 || c == '\r' || c == '\n' || c == '\t') { sb.Append(' '); continue; }
                sb.Append(c);
            }
            string s = sb.ToString();
            if (!keepNewlines) s = Regex.Replace(s, @"\s+", " ");
            s = Regex.Replace(s, @"\s*,\s*(,\s*)+", ", ");
            s = Regex.Replace(s, @",\s*$", "");
            if (keepNewlines) s = Regex.Replace(s, @"[ \t]+\n", "\n");
            return s.Trim();
        }

        // =========================================================
        // 🛠️ 辅助方法
        // =========================================================

        private static string SanitizePrompt(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            string output = input.Replace("，", ",").Replace("。", ".").Replace("（", "(").Replace("）", ")");
            output = output.Replace("\r", " ").Replace("\n", " ");
            output = Regex.Replace(output, @"\s+", " ");
            return output.Trim();
        }

        private static bool ContainsNonAscii(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] > 127) return true;
            }
            return false;
        }

        private static string HumanizeDefName(string defName)
        {
            if (string.IsNullOrEmpty(defName)) return "";
            string s = Regex.Replace(defName, @"^(Apparel|Hair|Trait|Backstory)_+", "", RegexOptions.IgnoreCase);
            s = s.Replace("_", " ").Replace("-", " ");
            s = Regex.Replace(s, @"([a-z])([A-Z])", "$1 $2");
            s = Regex.Replace(s, @"\s+", " ").Trim().ToLower();
            return s;
        }

        private static string GetHairStyleDescription(HairDef hairDef)
        {
            if (hairDef == null) return "hair";
            string label = hairDef.label ?? "";
            if (!ContainsNonAscii(label) && !string.IsNullOrWhiteSpace(label))
                return label.ToLower() + " hair";

            string fromDef = HumanizeDefName(hairDef.defName);
            if (!string.IsNullOrWhiteSpace(fromDef))
                return $"{fromDef} hairstyle ({label})";

            return label;
        }

        private static string GetBackstoryTitleDescription(BackstoryDef bs)
        {
            if (bs == null) return "";
            string title = (bs.title ?? "").Replace("(", "").Replace(")", "");
            if (!ContainsNonAscii(title) && !string.IsNullOrWhiteSpace(title))
                return title;
            string fromDef = HumanizeDefName(bs.defName);
            if (!string.IsNullOrWhiteSpace(fromDef))
                return $"{fromDef} ({title})";
            return title;
        }

        private static string GetEyeColorDescription(Pawn pawn)
        {
            // 1. 优先从基因读取 (Biotech)
            if (pawn.genes != null)
            {
                string leftEyeColor = null;
                string rightEyeColor = null;
                string generalEyeColor = null;

                foreach (var gene in pawn.genes.GenesListForReading)
                {
                    if (gene.def.renderNodeProperties == null) continue;
                    foreach (var node in gene.def.renderNodeProperties)
                    {
                        if (node.texPath == null || !node.color.HasValue) continue;
                        string path = node.texPath.ToLower();
                        string colorName = ColorLibrary.GetBestMatch(node.color.Value, "eye");
                        if (path.Contains("eye") || path.Contains("pupil"))
                        {
                            if (path.Contains("left")) leftEyeColor = colorName;
                            else if (path.Contains("right")) rightEyeColor = colorName;
                            else generalEyeColor = colorName;
                        }
                    }
                }
                if (leftEyeColor != null && rightEyeColor != null)
                {
                    if (leftEyeColor == rightEyeColor) return $"{leftEyeColor} eyes";
                    return $"heterochromia, {leftEyeColor} left eye, {rightEyeColor} right eye";
                }
                if (generalEyeColor != null) return $"{generalEyeColor} eyes";
            }

            // 2. 兜底逻辑：根据发色生成眼睛描述
            Color hair = pawn.story.HairColor;
            if (hair.r < 0.3f && hair.g < 0.2f) return "brown eyes";
            if (hair.r > 0.8f && hair.g > 0.8f && hair.b < 0.7f) return "blue eyes";
            if (hair.r > 0.8f && hair.g < 0.5f) return "green eyes";
            if (hair.r > 0.8f && hair.g > 0.8f && hair.b > 0.8f) return "grey eyes";

            return "eyes with distinct iris";
        }

        /// <summary>
        /// 判断服装的 DrawColor 是否代表真实的整衣染色。
        /// DrawColor = (1,1,1) / (255,255,255) 在 RimWorld 渲染管线中是着色器中性乘数（不染色、保持贴图原色），
        /// 绝不能描述为 "pure white"；图生图模式下蒙版服装（useWornGraphicMask / CutoutComplex）也不额外加颜色词。
        /// </summary>
        private static bool ShouldUseApparelDrawColor(Apparel item, bool isImg2ImgMode)
        {
            if (item == null) return false;

            Color c = item.DrawColor;

            // 1. 白色 (1,1,1) 是贴图原色直通乘数（不染色），不能当成纯白衣服
            if (c.r >= 0.97f && c.g >= 0.97f && c.b >= 0.97f)
                return false;

            // 2. 无材质、且 CompColorable 未激活染色时，若 graphicData 为默认白则忽略
            CompColorable comp = item.GetComp<CompColorable>();
            bool hasActiveCompColor = comp != null && comp.Active;
            if (item.Stuff == null && !hasActiveCompColor && item.StyleDef?.color == null)
            {
                Color gdColor = item.def.graphicData != null ? item.def.graphicData.color : Color.white;
                if (gdColor.r >= 0.97f && gdColor.g >= 0.97f && gdColor.b >= 0.97f)
                    return false;
            }

            // 3. 图生图模式下，若服装使用蒙版着色（useWornGraphicMask 或 CutoutComplex），
            //    DrawColor 仅染局部细节（甚至空白蒙版完全不染），参考图已包含真实颜色，不额外加颜色前缀
            if (isImg2ImgMode && item.def.apparel != null)
            {
                if (item.def.apparel.useWornGraphicMask)
                    return false;
                if (item.def.graphicData?.shaderType != null &&
                    item.def.graphicData.shaderType.defName == "CutoutComplex")
                    return false;
            }

            return true;
        }

        private static string FormatApparelName(ThingDef def)
        {
            if (def == null) return "clothes";
            string label = (def.label ?? "").ToLower();
            if (!ContainsNonAscii(label) && !string.IsNullOrWhiteSpace(label))
                return label;

            string enRoot = HumanizeDefName(def.defName);
            if (!string.IsNullOrWhiteSpace(enRoot) && !string.Equals(enRoot, label, StringComparison.OrdinalIgnoreCase))
                return $"{label} ({enRoot})";

            return label;
        }

        private static string GetWeaponDescription(Pawn p)
        {
            ThingWithComps weapon = p?.equipment?.Primary;
            if (weapon == null || weapon.def == null) return "";
            return "wielding " + FormatApparelName(weapon.def);
        }

        private static string GetApparelDescription(Pawn p, bool readQuality, bool isImg2ImgMode = false)
        {
            if (p.apparel == null || p.apparel.WornApparel.Count == 0)
            {
                if (p.story.traits != null && p.story.traits.HasTrait(TraitDefOf.Nudist)) return "nude, naked";
                return "wearing simple clothes";
            }
            List<string> clothes = new List<string>();
            foreach (var item in p.apparel.WornApparel)
            {
                string itemName = FormatApparelName(item.def);
                if (ShouldUseApparelDrawColor(item, isImg2ImgMode))
                {
                    string colorName = ColorLibrary.GetBestMatch(item.DrawColor);
                    clothes.Add($"{colorName} {itemName}");
                }
                else
                {
                    clothes.Add(itemName);
                }
            }
            string baseDesc = "wearing " + string.Join(", ", clothes);
            if (readQuality)
            {
                float minHp = 1f;
                foreach (var item in p.apparel.WornApparel) { float hp = (float)item.HitPoints / item.MaxHitPoints; if (hp < minHp) minHp = hp; }
                if (minHp < 0.3f) return $"tattered clothes, torn fabric, {baseDesc}";
                if (minHp < 0.6f) return $"worn out clothes, dirty, {baseDesc}";
            }
            return baseDesc;
        }

        private static string GetDynamicRaceDescription(Pawn pawn)
        {
            StringBuilder descBuilder = new StringBuilder();
            if (pawn.def.description != null) { string clean = CheckAndClean(pawn.def.description); if (!string.IsNullOrEmpty(clean)) descBuilder.Append(clean).Append(" "); }
            if (pawn.genes != null && pawn.genes.Xenotype != null && pawn.genes.Xenotype != XenotypeDefOf.Baseliner) { if (pawn.genes.Xenotype.label != pawn.def.label) { string clean = CheckAndClean(pawn.genes.Xenotype.description); if (!string.IsNullOrEmpty(clean)) descBuilder.Append(clean).Append(" "); } }
            return descBuilder.ToString().Trim();
        }

        private static string CheckAndClean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string lowerText = text.ToLower();
            if (!VisualKeywords.Any(k => lowerText.Contains(k))) return "";
            string clean = Regex.Replace(text, "<.*?>", " ");
            clean = clean.Replace("\n", " ").Replace("\r", " ");
            clean = Regex.Replace(clean, @"\s+", " ");
            if (clean.Length > 200) { clean = clean.Substring(0, 200); int lastDot = clean.LastIndexOf('.'); if (lastDot > 0) clean = clean.Substring(0, lastDot + 1); }
            return clean;
        }

        private static string GetAgeDescription(Pawn p) { float lifeExpectancy = p.def.race.lifeExpectancy; float age = p.ageTracker.AgeBiologicalYearsFloat; float progress = age / lifeExpectancy; if (progress < 0.15f) return "child, young face"; if (progress < 0.25f) return "teenager, young"; if (progress < 0.65f) return "adult, mature"; if (progress < 0.85f) return "middle aged, mature face"; return "elderly, wrinkled face, old"; }
        private static string GetBodyDescription(Pawn p) { if (p.story.bodyType == BodyTypeDefOf.Thin) return "slender body, thin"; if (p.story.bodyType == BodyTypeDefOf.Fat) return "chubby, overweight, round face"; if (p.story.bodyType == BodyTypeDefOf.Hulk) return "muscular, broad shoulders, strong build"; return ""; }

        private static string GetHealthDescription(Pawn p)
        {
            if (p?.health?.hediffSet == null) return "";
            List<string> tags = new List<string>();
            bool hasBandages = false;
            bool hasBleeding = false;
            bool hasFaceScar = false;
            bool hasBionicEye = false;
            bool hasProstheticLimb = false;

            foreach (Hediff h in p.health.hediffSet.hediffs)
            {
                if (h == null) continue;
                string partName = h.Part?.def?.defName?.ToLower() ?? "";

                if (h is Hediff_Injury inj)
                {
                    if (inj.IsPermanent())
                    {
                        if (partName.Contains("eye") || partName.Contains("head") || partName.Contains("face") || partName.Contains("nose") || partName.Contains("jaw"))
                            hasFaceScar = true;
                    }
                    else
                    {
                        if (inj.IsTended()) hasBandages = true;
                        if (inj.Bleeding) hasBleeding = true;
                    }
                }
                else if (h is Hediff_AddedPart)
                {
                    string hDef = h.def?.defName?.ToLower() ?? "";
                    if (partName.Contains("eye") && (hDef.Contains("bionic") || hDef.Contains("archotech")))
                        hasBionicEye = true;
                    else if (partName.Contains("arm") || partName.Contains("shoulder") || partName.Contains("leg") || partName.Contains("hand"))
                        hasProstheticLimb = true;
                }
            }

            if (hasBleeding) tags.Add("fresh battle wounds");
            if (hasBandages) tags.Add("bandages");
            if (hasFaceScar) tags.Add("facial scar");
            if (hasBionicEye) tags.Add("glowing bionic eye");
            if (hasProstheticLimb) tags.Add("mechanical prosthetic limb");

            return string.Join(", ", tags);
        }

        private static string TranslateTraitToEnglish(Trait t)
        {
            if (t?.def == null) return "";
            // 玩家特性覆盖优先；返回 null 才走内置映射
            string overridePhrase = TraitOverrideStore.Resolve(t);
            if (overridePhrase != null) return overridePhrase;

            string defName = t.def.defName;
            int deg = t.Degree;

            switch (defName)
            {
                case "Bloodlust": return "fierce menacing expression";
                case "Kind": return "gentle warm smile";
                case "Psychopath": return "cold emotionless gaze";
                case "Cannibal": return "eerie unsettling smile";
                case "Brawler": return "confident battle-ready posture";
                case "Masochist": return "flushed feverish expression";
                case "Wimp": return "timid nervous expression";
                case "Nimble": return "agile poised stance";
                case "Tough": return "sturdy resilient demeanor";
                case "Ascetic": return "humble stoic demeanor";
                case "Greedy":
                case "Jealous": return "haughty proud expression";
                case "Abrasive":
                case "AnnoyingVoice": return "smug defiant grin";
                case "CreepyBreathing": return "gloomy mysterious aura";
                case "Pyromaniac": return "wild excited eyes";
                case "Nudist": return "carefree uninhibited expression";
                case "Gay":
                case "Bisexual":
                case "Asexual": return ""; // 性取向不直接影响外貌立绘，避免产生多余噪声标签
                case "NaturalMood":
                    if (deg > 0) return "cheerful bright smile";
                    if (deg < 0) return "melancholic gloomy expression";
                    break;
                case "Nerves":
                    if (deg > 0) return "calm composed gaze";
                    if (deg < 0) return "anxious tense expression";
                    break;
                case "Beauty":
                    if (deg > 0) return "stunningly attractive face";
                    if (deg < 0) return "rough weathered face";
                    break;
                case "Industriousness":
                    if (deg > 0) return "focused diligent expression";
                    if (deg < 0) return "lazy relaxed expression";
                    break;
            }

            string label = (t.Label ?? "").Replace("，", ",");
            if (!ContainsNonAscii(label)) return label;

            string enTrait = HumanizeDefName(defName);
            if (!string.IsNullOrWhiteSpace(enTrait))
                return $"{enTrait} demeanor ({label})";

            return label;
        }
    }
}
