using UnityEngine;
using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace RimAiVinci
{
    public class Window_Gallery : MainTabWindow
    {
        private ArtDataStore dataStore;
        private List<Pawn> allPawns = new List<Pawn>();
        private List<Pawn> displayPawns = new List<Pawn>();

        private Pawn selectedPawn = null;
        private List<ArtData> currentGallery = new List<ArtData>();

        private Vector2 scrollPosLeft = Vector2.zero;
        private Vector2 scrollPosRight = Vector2.zero;
        private Dictionary<string, Texture2D> textureCache = new Dictionary<string, Texture2D>();

        private string currentActivePath = null;
        private string searchKeyword = "";
        private int selectedTab = 0;
        private bool showAllPawns = false;
        private bool showDeadPawns = false;
        private static readonly string[] TabKeys = { "RAV_Gallery_TabHuman", "RAV_Gallery_TabAnimal", "RAV_Gallery_TabMechanoid" };

        public override Vector2 InitialSize => new Vector2(1000f, 760f);

        public Window_Gallery() { this.doCloseX = true; this.doCloseButton = false; this.draggable = true; this.resizeable = true; }
        public override void PreOpen() { base.PreOpen(); RefreshData(); }
        public override void PostClose() { base.PostClose(); ClearCache(); }
        private void ClearCache() { foreach (var tex in textureCache.Values) if (tex != null) UnityEngine.Object.Destroy(tex); textureCache.Clear(); }

        private PawnPortraitType CurrentFilterType
        {
            get
            {
                switch (selectedTab)
                {
                    case 1: return PawnPortraitType.Animal;
                    case 2: return PawnPortraitType.Mechanoid;
                    default: return PawnPortraitType.Human;
                }
            }
        }

        private void RefreshData()
        {
            dataStore = Find.World.GetComponent<ArtDataStore>();
            allPawns.Clear();
            HashSet<int> added = new HashSet<int>();

            if (Find.CurrentMap != null)
            {
                var mapPawns = Find.CurrentMap.mapPawns;
                if (showAllPawns)
                {
                    foreach (Pawn p in mapPawns.AllPawns)
                    {
                        if (added.Add(p.thingIDNumber))
                            allPawns.Add(p);
                    }
                }
                else
                {
                    foreach (Pawn p in mapPawns.FreeColonistsAndPrisoners)
                    {
                        if (added.Add(p.thingIDNumber))
                            allPawns.Add(p);
                    }
                    foreach (Pawn p in mapPawns.AllPawns)
                    {
                        if (PawnPortraitTypeHelper.GetPawnType(p) != PawnPortraitType.Human &&
                            (p.Faction == Faction.OfPlayer || p.Faction == null) &&
                            added.Add(p.thingIDNumber))
                            allPawns.Add(p);
                    }
                }
            }

            if (showAllPawns)
            {
                foreach (Pawn p in Find.World.worldPawns.AllPawnsAlive)
                {
                    if (added.Add(p.thingIDNumber))
                        allPawns.Add(p);
                }
            }

            if (showDeadPawns)
            {
                foreach (Pawn dp in DeadPawnFinder.GetDeadColonists())
                {
                    if (added.Add(dp.thingIDNumber))
                        allPawns.Add(dp);
                }
            }

            allPawns.Sort((a, b) =>
            {
                string na = a.Name != null ? a.Name.ToStringShort : a.def.label;
                string nb = b.Name != null ? b.Name.ToStringShort : b.def.label;
                return na.CompareTo(nb);
            });

            UpdateDisplayList();

            if (selectedPawn == null && displayPawns.Count > 0) SelectPawn(displayPawns[0]);
            else if (selectedPawn != null && !allPawns.Any(p => p.thingIDNumber == selectedPawn.thingIDNumber)) selectedPawn = displayPawns.Count > 0 ? displayPawns[0] : null;

            RefreshCurrentGalleryList();
        }

        private void UpdateDisplayList()
        {
            displayPawns.Clear();
            var filterType = CurrentFilterType;
            var filtered = allPawns.Where(p => PawnPortraitTypeHelper.GetPawnType(p) == filterType);

            if (string.IsNullOrEmpty(searchKeyword))
            {
                displayPawns.AddRange(filtered);
            }
            else
            {
                string key = searchKeyword.ToLower();
                displayPawns.AddRange(filtered.Where(p =>
                {
                    string name = p.Name != null ? p.Name.ToStringShort.ToLower() : p.def.label.ToLower();
                    return name.Contains(key);
                }));
            }
        }

        private void SelectPawn(Pawn p)
        {
            selectedPawn = p;
            RefreshCurrentGalleryList();
        }

        private void RefreshCurrentGalleryList()
        {
            if (selectedPawn != null && dataStore != null)
            {
                currentGallery = dataStore.GetArtForPawn(selectedPawn);
                currentActivePath = dataStore.GetActivePortraitPath(selectedPawn);
            }
            else
            {
                currentGallery = new List<ArtData>();
                currentActivePath = null;
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (selectedPawn != null && dataStore != null)
            {
                int actualCount = dataStore.GetArtForPawn(selectedPawn).Count;
                if (actualCount != currentGallery.Count) RefreshCurrentGalleryList();
            }

            Rect cloudBtnRect = new Rect(inRect.width - 142f, 12f, 126f, 30f);
            Rect header = new Rect(0f, 0f, inRect.width, 56f);
            RAVTheme.HeaderBand(header, "RAV_Gallery_Title".Translate().ToString(), "RAV_Gallery_TitleDesc".Translate().ToString(), cloudBtnRect);

            bool cloudReady = CloudConfig.IsReady && Current.ProgramState == ProgramState.Playing;
            if (Widgets.ButtonText(cloudBtnRect, "RAV_Cloud_Open".Translate(), true, false, cloudReady))
            {
                Find.WindowStack.Add(new Window_CloudLibrary());
            }

            float topY = 66f;
            float tabWidth = (inRect.width - 8f) / TabKeys.Length;
            for (int i = 0; i < TabKeys.Length; i++)
            {
                Rect tabRect = new Rect(i * (tabWidth + 4f), topY, tabWidth, 30f);
                bool isSelected = (i == selectedTab);
                if (RAVTheme.Pill(tabRect, TabKeys[i].Translate().ToString(), isSelected))
                {
                    if (selectedTab != i)
                    {
                        selectedTab = i;
                        selectedPawn = null;
                        UpdateDisplayList();
                        if (displayPawns.Count > 0) SelectPawn(displayPawns[0]);
                    }
                }
            }
            topY += 38f;

            float btnHeight = 28f;
            float rightX = inRect.width;

            Rect scanRect = new Rect(rightX - 180f, topY, 180f, btnHeight);
            rightX -= 185f;
            if (Widgets.ButtonText(scanRect, "RAV_Gallery_ScanRecover".Translate()))
            {
                int count = ArtFileSystem.ScanAndReconcile(dataStore);
                if (count > 0) { Messages.Message("RAV_Gallery_Recovered".Translate(count), MessageTypeDefOf.TaskCompletion); RefreshData(); }
                else Messages.Message("RAV_Gallery_NoLost".Translate(), MessageTypeDefOf.NeutralEvent);
            }

            Rect folderRect = new Rect(rightX - 170f, topY, 170f, btnHeight);
            rightX -= 175f;
            if (Widgets.ButtonText(folderRect, "RAV_Btn_OpenGallery".Translate())) Application.OpenURL(ArtFileSystem.GetActualSaveDir());

            string filterLabel = showAllPawns ? "RAV_Gallery_ShowColony".Translate() : "RAV_Gallery_ShowAll".Translate();
            Rect filterRect = new Rect(rightX - 160f, topY, 160f, btnHeight);
            rightX -= 165f;
            if (Widgets.ButtonText(filterRect, filterLabel))
            {
                showAllPawns = !showAllPawns;
                RefreshData();
            }

            string deadLabel = showDeadPawns ? "RAV_Gallery_OnlyAlive".Translate() : "RAV_Gallery_ShowDead".Translate();
            Rect deadRect = new Rect(rightX - 130f, topY, 130f, btnHeight);
            rightX -= 135f;
            if (Widgets.ButtonText(deadRect, deadLabel))
            {
                showDeadPawns = !showDeadPawns;
                RefreshData();
            }

            topY += 38f;

            float margin = 12f;
            float leftWidth = 210f;
            float contentHeight = inRect.height - topY;
            Rect rectLeft = new Rect(0f, topY, leftWidth, contentHeight);
            DrawPawnList(rectLeft);

            Rect rectRight = new Rect(leftWidth + margin, topY, inRect.width - leftWidth - margin, contentHeight);
            DrawGalleryGrid(rectRight);
        }

        private void DrawPawnList(Rect rect)
        {
            RAVTheme.Card(rect, false, false);
            Rect inner = rect.ContractedBy(12f);

            Rect searchRect = new Rect(inner.x, inner.y + 18f, inner.width, 28f);
            RAVTheme.SectionTitle(new Rect(inner.x, inner.y, inner.width, 16f), "RAV_Gallery_Search".Translate().ToString());
            string oldSearch = searchKeyword;
            searchKeyword = Widgets.TextField(searchRect, searchKeyword);
            if (searchKeyword != oldSearch) UpdateDisplayList();

            RAVTheme.Label(new Rect(inner.x, searchRect.yMax + 6f, inner.width, 16f),
                "RAV_Gallery_PawnCount".Translate(displayPawns.Count).ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);

            float listY = searchRect.yMax + 28f;
            float listHeight = inner.yMax - listY;
            Rect listRect = new Rect(inner.x, listY, inner.width, listHeight);

            Rect viewRect = new Rect(0f, 0f, listRect.width - 16f, displayPawns.Count * 34f);
            Widgets.BeginScrollView(listRect, ref scrollPosLeft, viewRect);

            float y = 0f;
            foreach (Pawn p in displayPawns)
            {
                Rect rowRect = new Rect(0f, y, viewRect.width, 30f);
                bool isSelected = (selectedPawn == p);
                if (isSelected)
                {
                    RAVTheme.Fill(rowRect, RAVTheme.AccentSoft);
                    RAVTheme.Fill(new Rect(rowRect.x, rowRect.y, 3f, rowRect.height), RAVTheme.Accent);
                }
                else if (Mouse.IsOver(rowRect))
                {
                    RAVTheme.Fill(rowRect, RAVTheme.PanelAlt);
                }

                if (Widgets.ButtonInvisible(rowRect)) SelectPawn(p);

                Color nameColor = isSelected ? RAVTheme.Accent : (p.Dead ? RAVTheme.Danger : RAVTheme.TextMain);
                string displayName = (p.Dead ? "† " : "") + (p.Name != null ? p.Name.ToStringShort : p.def.label);
                RAVTheme.Label(new Rect(8f, y, viewRect.width - 12f, 30f), displayName, GameFont.Small, nameColor, TextAnchor.MiddleLeft);
                y += 34f;
            }
            Widgets.EndScrollView();
        }

        private void DrawGalleryGrid(Rect rect)
        {
            RAVTheme.Card(rect, false, false);
            float topBarHeight = 46f;
            Rect topBarRect = new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 30f);

            if (selectedPawn != null)
            {
                string pawnLabel = selectedPawn.Name != null ? selectedPawn.Name.ToStringShort : selectedPawn.def.label;
                string btnLabel = "RAV_Gallery_CreateNew".Translate(pawnLabel);
                Rect createRect = new Rect(topBarRect.x, topBarRect.y, topBarRect.width - 156f, topBarRect.height);
                Rect layoutRect = new Rect(topBarRect.xMax - 148f, topBarRect.y, 148f, topBarRect.height);
                if (Widgets.ButtonText(createRect, btnLabel)) Find.WindowStack.Add(new Window_ArtCreator(selectedPawn));
                if (Widgets.ButtonText(layoutRect, "RAV_Layout_OpenButton".Translate()))
                    Find.WindowStack.Add(new Window_PortraitLayout(selectedPawn));
            }
            else
            {
                RAVTheme.Label(topBarRect, "RAV_Gallery_SelectPawn".Translate().ToString(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            }

            Rect gridRect = new Rect(rect.x + 8f, rect.y + topBarHeight, rect.width - 8f, rect.height - topBarHeight);
            if (currentGallery == null || currentGallery.Count == 0)
            {
                RAVTheme.Label(gridRect, "RAV_Gallery_NoArt".Translate().ToString(), GameFont.Medium, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
                return;
            }

            float cellGap = 12f;
            float minCardWidth = 170f;
            int columns = Mathf.Max(1, Mathf.FloorToInt((gridRect.width - 8f + cellGap) / (minCardWidth + cellGap)));
            float cardWidth = (gridRect.width - 8f - (columns - 1) * cellGap) / columns;
            float cellHeight = cardWidth + 100f;
            int rows = Mathf.CeilToInt((float)currentGallery.Count / columns);
            Rect viewRect = new Rect(0f, 0f, gridRect.width - 16f, rows * cellHeight);

            Widgets.BeginScrollView(gridRect, ref scrollPosRight, viewRect);
            for (int i = 0; i < currentGallery.Count; i++)
            {
                ArtData art = currentGallery[i];
                int col = i % columns;
                int row = i / columns;
                Rect cellRect = new Rect(col * (cardWidth + cellGap) + 4f, row * cellHeight + 4f, cardWidth, cardWidth + 92f);
                DrawArtCell(cellRect, art);
            }
            Widgets.EndScrollView();
        }

        private void DrawArtCell(Rect rect, ArtData art)
        {
            bool hover = Mouse.IsOver(rect);
            RAVTheme.Card(rect, hover, art.relativePath == currentActivePath);

            Texture2D tex = null;
            if (textureCache.ContainsKey(art.relativePath)) tex = textureCache[art.relativePath];
            else { tex = ArtFileSystem.LoadTextureFromDisk(art.relativePath); if (tex != null) textureCache[art.relativePath] = tex; }

            float imgSize = rect.width - 12f;
            Rect imgRect = new Rect(rect.x + 6f, rect.y + 6f, imgSize, imgSize);
            bool isActive = (art.relativePath == currentActivePath);
            RAVTheme.Fill(imgRect, RAVTheme.ThumbBg);

            if (tex != null)
            {
                Widgets.DrawTextureFitted(imgRect.ContractedBy(1f), tex, 1f);
                if (Widgets.ButtonInvisible(imgRect)) Find.WindowStack.Add(new Dialog_ShowImage(tex, art, selectedPawn));
            }
            else
            {
                RAVTheme.Label(imgRect, "RAV_Gallery_FileLost".Translate().ToString(), GameFont.Tiny, RAVTheme.Danger, TextAnchor.MiddleCenter);
            }

            if (isActive)
            {
                RAVTheme.Badge(new Rect(rect.x + 6f, rect.y + 6f, 62f, 20f), "RAV_Gallery_Active".Translate().ToString(), RAVTheme.Accent, new Color(0.10f, 0.08f, 0.02f));
            }

            if (art.isMemorial)
            {
                RAVTheme.Badge(new Rect(rect.xMax - 6f - 56f, rect.y + 6f, 56f, 20f), "RAV_ArtCreator_Memorial".Translate().ToString(), new Color(0.34f, 0.13f, 0.13f, 0.95f), RAVTheme.TextMain);
            }

            float titleY = imgRect.yMax + 4f;
            RAVTheme.Label(new Rect(rect.x + 8f, titleY, rect.width - 16f, 20f), art.title ?? "", GameFont.Small, RAVTheme.TextMain, TextAnchor.MiddleLeft);
            RAVTheme.Label(new Rect(rect.x + 8f, titleY + 18f, rect.width - 16f, 16f),
                string.IsNullOrEmpty(art.model) ? "" : art.model, GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);

            float btnY = titleY + 38f;
            float halfWidth = (rect.width - 22f) / 2f;
            Rect activeRect = new Rect(rect.x + 8f, btnY, halfWidth, 26f);
            Rect deleteRect = new Rect(activeRect.xMax + 6f, btnY, halfWidth, 26f);

            if (isActive)
            {
                RAVTheme.Fill(activeRect, RAVTheme.AccentSoft);
                RAVTheme.Label(activeRect, "RAV_Gallery_InUse".Translate().ToString(), GameFont.Tiny, RAVTheme.Accent, TextAnchor.MiddleCenter);
            }
            else if (Widgets.ButtonText(activeRect, "RAV_Gallery_SetActive".Translate()))
            {
                dataStore.SetActivePortrait(selectedPawn.ThingID, art.relativePath);
                currentActivePath = art.relativePath;
                Messages.Message("RAV_Gallery_PortraitUpdated".Translate(), MessageTypeDefOf.TaskCompletion);
            }

            if (Widgets.ButtonText(deleteRect, "RAV_Gallery_Delete".Translate(), true, true, true)) DeleteArt(art);

            if (PawnPortraitTypeHelper.CanAIGenerate(selectedPawn))
            {
                Rect stateRect = new Rect(rect.x + 8f, btnY + 31f, rect.width - 16f, 24f);
                if (Widgets.ButtonText(stateRect, "RAV_Gallery_SetState".Translate())) OpenStateMenu(art);
            }

            if (hover) RAVTheme.Outline(rect, RAVTheme.Accent, 2f);
        }

        private void OpenStateMenu(ArtData art)
        {
            List<FloatMenuOption> opts = new List<FloatMenuOption>();
            opts.Add(new FloatMenuOption("RAV_State_GenNew".Translate(), () =>
            {
                List<FloatMenuOption> stateOpts = new List<FloatMenuOption>();
                foreach (PortraitState st in System.Enum.GetValues(typeof(PortraitState)))
                {
                    PortraitState state = st;
                    stateOpts.Add(new FloatMenuOption(PortraitStateHelper.GetStateLabelKey(state).Translate(), () =>
                    {
                        Find.WindowStack.Add(new Window_ArtCreator(selectedPawn, state));
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(stateOpts));
            }));

            foreach (PortraitState st in System.Enum.GetValues(typeof(PortraitState)))
            {
                PortraitState state = st;
                bool assigned = dataStore.GetStatesFor(selectedPawn.ThingID, art.relativePath).Contains(state);
                string label = (assigned ? "● " : "") + PortraitStateHelper.GetStateLabelKey(state).Translate();
                opts.Add(new FloatMenuOption(label, () =>
                {
                    dataStore.SetStatePortrait(selectedPawn.ThingID, state, art.relativePath);
                    Messages.Message("RAV_Gallery_PortraitUpdated".Translate(), MessageTypeDefOf.TaskCompletion);
                }));
            }
            opts.Add(new FloatMenuOption("RAV_State_ClearAll".Translate(), () => dataStore.ClearAllStatesFor(selectedPawn.ThingID)));
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        private void DeleteArt(ArtData art)
        {
            if (textureCache.ContainsKey(art.relativePath)) { UnityEngine.Object.Destroy(textureCache[art.relativePath]); textureCache.Remove(art.relativePath); }
            string fullPath = Path.Combine(ArtFileSystem.GetActualSaveDir(), art.relativePath);
            if (File.Exists(fullPath)) { try { File.Delete(fullPath); } catch { } }

            Find.World.GetComponent<ArtDataStore>().RemoveArt(art);
            RefreshData();
        }
    }
}
