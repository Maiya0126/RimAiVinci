using Verse;
using RimWorld;
using System.Collections.Generic;
using UnityEngine;

namespace RimAiVinci
{
    public enum PawnPortraitType { Human, Animal, Mechanoid }

    public enum PortraitState { Normal = 0, Happy = 1, Injured = 2, MentalBreak = 3, Sleeping = 4, Drunk = 5, Sick = 6, Hungry = 7, Tired = 8, Combat = 9, Low = 10, Pain = 11, Angry = 12, Hot = 13, Cold = 14, Love = 15 }

    public static class PortraitStateHelper
    {
        private const float StateCacheDuration = 0.25f;
        // 弱状态需要持续满足这么久才切入/切出，避免在阈值附近闪烁
        private const float WeakStateHoldDuration = 2f;
        private const float HighMoodThreshold = 0.65f;
        private const float LowMoodThreshold = 0.2f;
        private const float PainThreshold = 0.15f;

        private class StateEntry
        {
            public PortraitState displayed;
            public PortraitState pending;
            public bool hasPending;
            public float pendingSince;
            public float lastEval;
        }

        private static HediffDef alcoholHighDef;
        private static bool alcoholLookupDone;
        private static readonly Dictionary<string, StateEntry> stateEntries = new Dictionary<string, StateEntry>();

        public static PortraitState GetCurrentState(Pawn p)
        {
            if (p == null) return PortraitState.Normal;

            float now = Time.realtimeSinceStartup;
            string id = p.ThingID;

            StateEntry entry;
            if (!stateEntries.TryGetValue(id, out entry))
            {
                entry = new StateEntry { displayed = ComputeCurrentState(p), lastEval = now };
                stateEntries[id] = entry;
                return entry.displayed;
            }

            if (now - entry.lastEval < StateCacheDuration) return entry.displayed;

            PortraitState raw = ComputeCurrentState(p);
            entry.lastEval = now;

            if (raw == entry.displayed)
            {
                entry.hasPending = false;
                return entry.displayed;
            }

            // 强状态立即切换；从弱状态切回平常也要等 2 秒，其余弱点候选需持续满足 2 秒
            bool leavingWeakToNormal = IsWeakState(entry.displayed) && raw == PortraitState.Normal;
            if (!IsWeakState(raw) && !leavingWeakToNormal)
            {
                entry.displayed = raw;
                entry.hasPending = false;
                return entry.displayed;
            }

            // 切入弱状态、弱状态之间切换，或弱状态消退回平常：要求候选状态持续满足 WeakStateHoldDuration
            if (entry.hasPending && entry.pending == raw)
            {
                if (now - entry.pendingSince >= WeakStateHoldDuration)
                {
                    entry.displayed = raw;
                    entry.hasPending = false;
                }
            }
            else
            {
                entry.pending = raw;
                entry.hasPending = true;
                entry.pendingSince = now;
            }
            return entry.displayed;
        }

        public static bool IsWeakState(PortraitState st)
        {
            return st == PortraitState.Happy || st == PortraitState.Low
                || st == PortraitState.Hungry || st == PortraitState.Tired;
        }

        private static PortraitState ComputeCurrentState(Pawn p)
        {
            try
            {
                if (p.health != null && p.health.Downed) return PortraitState.Injured;

                if (p.health != null && p.health.hediffSet != null)
                {
                    if (p.health.hediffSet.HasHediff(HediffDefOf.Heatstroke)) return PortraitState.Hot;
                    if (p.health.hediffSet.HasHediff(HediffDefOf.Hypothermia)) return PortraitState.Cold;
                }

                if (p.CurJobDef == JobDefOf.Lovin) return PortraitState.Love;

                if (!p.Awake()) return PortraitState.Sleeping;

                if (p.health != null && p.health.hediffSet != null && p.health.hediffSet.PainTotal > PainThreshold)
                    return PortraitState.Pain;

                if (p.MentalStateDef != null)
                {
                    string msd = p.MentalStateDef.defName;
                    if (msd == "Berserk" || msd == "BerserkPermanent" || msd == "SocialFighting")
                        return PortraitState.Angry;
                }
                if (p.InMentalState) return PortraitState.MentalBreak;

                if (IsInCombat(p)) return PortraitState.Combat;

                if (!alcoholLookupDone)
                {
                    alcoholHighDef = DefDatabase<HediffDef>.GetNamedSilentFail("AlcoholHigh");
                    alcoholLookupDone = true;
                }
                if (alcoholHighDef != null && p.health != null && p.health.hediffSet != null && p.health.hediffSet.HasHediff(alcoholHighDef))
                    return PortraitState.Drunk;

                if (p.health != null && p.health.hediffSet != null && p.health.hediffSet.HasImmunizableNotImmuneHediff())
                    return PortraitState.Sick;

                if (p.needs != null)
                {
                    if (p.needs.food != null && p.needs.food.CurLevel < 0.15f) return PortraitState.Hungry;
                    if (p.needs.rest != null && p.needs.rest.CurLevel < 0.15f) return PortraitState.Tired;
                    if (p.needs.mood != null)
                    {
                        float mood = p.needs.mood.CurLevel;
                        if (mood <= LowMoodThreshold) return PortraitState.Low;
                        if (mood >= HighMoodThreshold) return PortraitState.Happy;
                    }
                }
            }
            catch { }
            return PortraitState.Normal;
        }

        private static bool IsInCombat(Pawn p)
        {
            int mode = RimAiVinciMod.settings != null ? RimAiVinciMod.settings.combatPortraitMode : 1;
            if (mode <= 0) return false;

            try
            {
                if (p.Drafted && p.mindState != null && p.mindState.enemyTarget != null) return true;
                if (PawnUtility.IsFighting(p)) return true;
                if (mode >= 2 && p.Drafted) return true;
            }
            catch { }
            return false;
        }

        // 设置项变更、手动保存或指定状态后立即生效，清掉缓存与防抖中间状态
        public static void ClearStateCache()
        {
            stateEntries.Clear();
        }

        public static string GetStateLabelKey(PortraitState st)
        {
            switch (st)
            {
                case PortraitState.Happy: return "RAV_State_Happy";
                case PortraitState.Injured: return "RAV_State_Injured";
                case PortraitState.MentalBreak: return "RAV_State_Break";
                case PortraitState.Sleeping: return "RAV_State_Sleeping";
                case PortraitState.Drunk: return "RAV_State_Drunk";
                case PortraitState.Sick: return "RAV_State_Sick";
                case PortraitState.Hungry: return "RAV_State_Hungry";
                case PortraitState.Tired: return "RAV_State_Tired";
                case PortraitState.Combat: return "RAV_State_Combat";
                case PortraitState.Low: return "RAV_State_Low";
                case PortraitState.Pain: return "RAV_State_Pain";
                case PortraitState.Angry: return "RAV_State_Angry";
                case PortraitState.Hot: return "RAV_State_Hot";
                case PortraitState.Cold: return "RAV_State_Cold";
                case PortraitState.Love: return "RAV_State_Love";
                default: return "RAV_State_Normal";
            }
        }

        /// <summary>状态立绘的表情编辑前缀：只改表情，沿用参考肖像的其余一切</summary>
        public const string ExpressionEditPrefix =
            "Edit the provided portrait to change only the facial expression. " +
            "Keep the character identity, face shape, hairstyle, hair color, skin color, eye color, eyebrow color, clothing, pose, framing, lighting, background and art style exactly as in the original image. " +
            "Preserve the iris color, pupil shape, catchlights, eyelashes and eye shape; if the expression requires closed eyes, close the eyelids naturally and let the closed lids cover the eyes. " +
            "Change only the eyebrows, eyelids and mouth shape needed for the expression. " +
            "Make the expression readable at small portrait size. " +
            "Show exactly one character in one single clear view, keeping the original composition unchanged.";

        /// <summary>短表情句：只描写面部表情，配合 ExpressionEditPrefix 使用</summary>
        public static string GetStatePromptFragment(PortraitState st)
        {
            switch (st)
            {
                case PortraitState.Happy: return "a cheerful smile with bright relaxed eyes, joyful expression";
                case PortraitState.Injured: return "a pained, exhausted expression, visible bruises and a small bandage on the cheek, wounded look";
                case PortraitState.MentalBreak: return "a distraught, panicked expression with tearful eyes, trembling lips, emotionally broken";
                case PortraitState.Sleeping: return "a peaceful sleeping expression with both eyes closed, relaxed face";
                case PortraitState.Drunk: return "a tipsy, flushed face with a dizzy silly smile and half-lidded eyes";
                case PortraitState.Sick: return "a sickly pale face with feverish weak eyes, cold sweat and a weary expression";
                case PortraitState.Hungry: return "a hungry, weak expression with hollow cheeks and a tired gaze";
                case PortraitState.Tired: return "an exhausted face with dark circles under the eyes, half-closed sleepy eyes and a yawn";
                case PortraitState.Combat: return "an alert, battle-ready expression with focused eyes, slightly drawn brows and a firm closed mouth, calm not angry or frightened";
                case PortraitState.Low: return "a downcast, low-spirited expression with slightly drooping eyes and a subdued worried look";
                case PortraitState.Pain: return "a pained grimace with tight brows, narrowed eyes and a clenched mouth";
                case PortraitState.Angry: return "an angry expression with sharply furrowed brows, a fierce glare and a tightly clenched jaw";
                case PortraitState.Hot: return "an overheated, flushed face with sweat on the forehead and an exhausted weak look";
                case PortraitState.Cold: return "a pale, shivering face with blue-tinged lips and a tense cold expression";
                case PortraitState.Love: return "a bashful, affectionate expression with a soft blush on the cheeks, a shy smile and softened eyes";
                default: return "a calm, neutral everyday expression, mouth gently closed, natural gaze";
            }
        }
    }

    public static class PawnPortraitTypeHelper
    {
        public static PawnPortraitType GetPawnType(Pawn pawn)
        {
            if (pawn == null) return PawnPortraitType.Human;
            if (pawn.RaceProps == null) return PawnPortraitType.Human;
            if (pawn.RaceProps.IsMechanoid) return PawnPortraitType.Mechanoid;
            if (pawn.RaceProps.Animal) return PawnPortraitType.Animal;
            if (pawn.story == null) return PawnPortraitType.Animal;
            return PawnPortraitType.Human;
        }

        public static bool CanAIGenerate(Pawn pawn)
        {
            return GetPawnType(pawn) == PawnPortraitType.Human;
        }

        public static string GetSubFolder(PawnPortraitType type)
        {
            switch (type)
            {
                case PawnPortraitType.Animal: return "Animal";
                case PawnPortraitType.Mechanoid: return "Mechanoid";
                default: return "Human";
            }
        }
    }

    public class ArtData : IExposable
    {
        public string artID;
        public string pawnID;
        public string relativePath;
        public string prompt;
        public long timestamp;
        public string authorName;
        public string title;
        public PawnPortraitType pawnType = PawnPortraitType.Human;
        public bool isMemorial;

        // 云端库需要的生成信息（老存档没有这些字段，读取时会用默认值）
        public string provider = "";
        public string model = "";
        public string style = "";
        public int mode = 0;
        public float i2iStrength = 0f;
        public string negative = "";
        public int seed = 0;
        public string versionGroup = "";
        public int versionNumber = 0;

        public ArtData() { }

        public ArtData(string artId, string pId, string path, string pText, string pName)
        {
            this.artID = artId;
            this.pawnID = pId;
            this.relativePath = path;
            this.prompt = pText;
            this.authorName = pName;
            this.timestamp = System.DateTime.Now.Ticks;
            this.title = "Untitled";
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref artID, "artID");
            Scribe_Values.Look(ref pawnID, "pawnID");
            Scribe_Values.Look(ref relativePath, "relativePath");
            Scribe_Values.Look(ref prompt, "prompt");
            Scribe_Values.Look(ref timestamp, "timestamp");
            Scribe_Values.Look(ref authorName, "authorName");
            Scribe_Values.Look(ref title, "title", "Untitled");
            Scribe_Values.Look(ref pawnType, "pawnType", PawnPortraitType.Human);
            Scribe_Values.Look(ref isMemorial, "isMemorial", false);
            Scribe_Values.Look(ref provider, "ravProvider", "");
            Scribe_Values.Look(ref model, "ravModel", "");
            Scribe_Values.Look(ref style, "ravStyle", "");
            Scribe_Values.Look(ref mode, "ravMode", 0);
            Scribe_Values.Look(ref i2iStrength, "ravStrength", 0f);
            Scribe_Values.Look(ref negative, "ravNegative", "");
            Scribe_Values.Look(ref seed, "ravSeed", 0);
            Scribe_Values.Look(ref versionGroup, "ravVersionGroup", "");
            Scribe_Values.Look(ref versionNumber, "ravVersionNumber", 0);
        }
    }
}
