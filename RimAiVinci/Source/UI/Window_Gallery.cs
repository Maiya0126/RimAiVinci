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
        private Dictionary<string, string> selectedVersionByGroup = new Dictionary<string, string>();
        private string searchKeyword = "";
        private int selectedTab = 0;
        private bool showAllPawns = false;
        private bool showDeadPawns = false;
        private static readonly string[] TabKeys = { "RAV_Gallery_TabHuman", "RAV_Gallery_TabAnimal", "RAV_Gallery_TabMechanoid" };

        public override Vector2 InitialSize => new Vector2(1040f, 780f);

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
            RAVTheme.Fill(inRect, RAVTheme.Page);

            if (selectedPawn != null && dataStore != null)
            {
                int actualCount = dataStore.GetArtForPawn(selectedPawn).Count;
                if (actualCount != currentGallery.Count) RefreshCurrentGalleryList();
            }

            Rect cloudBtnRect = new Rect(inRect.width - 150f, 14f, 138f, 32f);
            Rect header = new Rect(0f, 0f, inRect.width, 62f);
            RAVTheme.HeaderBand(header, "RAV_Gallery_Title".Translate().ToString(), "RAV_Gallery_TitleDesc".Translate().ToString(), cloudBtnRect);

            bool cloudReady = CloudConfig.IsReady && Current.ProgramState == ProgramState.Playing;
            if (RAVTheme.ButtonText(cloudBtnRect, "RAV_Cloud_Open".Translate(), true, cloudReady))
            {
                Find.WindowStack.Add(new Window_CloudLibrary(selectedPawn));
            }

            float topY = 70f;
            float tabWidth = (inRect.width - 8f) / TabKeys.Length;
            for (int i = 0; i < TabKeys.Length; i++)
            {
                Rect tabRect = new Rect(i * (tabWidth + 4f), topY, tabWidth, 30f);
                if (RAVTheme.Tab(tabRect, TabKeys[i].Translate().ToString(), i == selectedTab))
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

            float btnHeight = 26f;
            float rightX = inRect.width;

            Rect scanRect = new Rect(rightX - 178f, topY, 178f, btnHeight);
            rightX -= 184f;
            if (RAVTheme.ButtonText(scanRect, "RAV_Gallery_ScanRecover".Translate(), false, true, GameFont.Tiny))
            {
                int count = ArtFileSystem.ScanAndReconcile(dataStore);
                if (count > 0) { Messages.Message("RAV_Gallery_Recovered".Translate(count), MessageTypeDefOf.TaskCompletion); RefreshData(); }
                else Messages.Message("RAV_Gallery_NoLost".Translate(), MessageTypeDefOf.NeutralEvent);
            }

            Rect folderRect = new Rect(rightX - 170f, topY, 170f, btnHeight);
            rightX -= 176f;
            if (RAVTheme.ButtonText(folderRect, "RAV_Btn_OpenGallery".Translate(), false, true, GameFont.Tiny)) Application.OpenURL(ArtFileSystem.GetActualSaveDir());

            string filterLabel = showAllPawns ? "RAV_Gallery_ShowColony".Translate() : "RAV_Gallery_ShowAll".Translate();
            Rect filterRect = new Rect(rightX - 160f, topY, 160f, btnHeight);
            rightX -= 166f;
            if (RAVTheme.ButtonText(filterRect, filterLabel, false, true, GameFont.Tiny))
            {
                showAllPawns = !showAllPawns;
                RefreshData();
            }

            string deadLabel = showDeadPawns ? "RAV_Gallery_OnlyAlive".Translate() : "RAV_Gallery_ShowDead".Translate();
            Rect deadRect = new Rect(rightX - 130f, topY, 130f, btnHeight);
            rightX -= 136f;
            if (RAVTheme.ButtonText(deadRect, deadLabel, false, true, GameFont.Tiny))
            {
                showDeadPawns = !showDeadPawns;
                RefreshData();
            }

            topY += 38f;

            float margin = 14f;
            float leftWidth = 222f;
            float contentHeight = inRect.height - topY - 2f;
            Rect rectLeft = new Rect(0f, topY, leftWidth, contentHeight);
            DrawPawnList(rectLeft);

            Rect rectRight = new Rect(leftWidth + margin, topY, inRect.width - leftWidth - margin, contentHeight);
            DrawGalleryGrid(rectRight);
        }

        private void DrawPawnList(Rect rect)
        {
            RAVTheme.Card(rect, false, false);
            Rect inner = rect.ContractedBy(14f);

            Rect searchRect = new Rect(inner.x, inner.y + 20f, inner.width, 28f);
            RAVTheme.SectionTitle(new Rect(inner.x, inner.y, inner.width, 16f), "RAV_Gallery_Search".Translate().ToString());
            string oldSearch = searchKeyword;
            searchKeyword = Widgets.TextField(searchRect, searchKeyword);
            if (searchKeyword != oldSearch) UpdateDisplayList();

            RAVTheme.Label(new Rect(inner.x, searchRect.yMax + 7f, inner.width, 16f),
                "RAV_Gallery_PawnCount".Translate(displayPawns.Count).ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);

            float listY = searchRect.yMax + 30f;
            float listHeight = inner.yMax - listY;
            Rect listRect = new Rect(inner.x, listY, inner.width, listHeight);

            Rect viewRect = new Rect(0f, 0f, listRect.width - 16f, displayPawns.Count * 32f);
            Widgets.BeginScrollView(listRect, ref scrollPosLeft, viewRect);

            float y = 0f;
            foreach (Pawn p in displayPawns)
            {
                Rect rowRect = new Rect(0f, y, viewRect.width, 30f);
                bool isSelected = (selectedPawn == p);
                if (isSelected)
                {
                    RAVTheme.Fill(rowRect, RAVTheme.AccentSoft);
                    RAVTheme.Fill(new Rect(rowRect.x, rowRect.y + 4f, 2f, rowRect.height - 8f), RAVTheme.Accent);
                }
                else if (Mouse.IsOver(rowRect))
                {
                    RAVTheme.Fill(rowRect, RAVTheme.PanelAlt);
                }

                if (Widgets.ButtonInvisible(rowRect)) SelectPawn(p);

                Color nameColor = isSelected ? RAVTheme.Ink : (p.Dead ? RAVTheme.Danger : RAVTheme.TextMain);
                string displayName = (p.Dead ? "† " : "") + (p.Name != null ? p.Name.ToStringShort : p.def.label);
                RAVTheme.Label(new Rect(10f, y, viewRect.width - 14f, 30f), displayName, GameFont.Tiny, nameColor, TextAnchor.MiddleLeft);
                y += 32f;
            }
            Widgets.EndScrollView();
        }

        private class VersionGroup
        {
            public string Key;
            public List<ArtData> Items = new List<ArtData>();
        }

        private List<VersionGroup> BuildVersionGroups()
        {
            List<VersionGroup> groups = new List<VersionGroup>();
            Dictionary<string, VersionGroup> map = new Dictionary<string, VersionGroup>();
            if (currentGallery == null) return groups;

            foreach (ArtData art in currentGallery)
            {
                if (art == null) continue;
                string key = string.IsNullOrEmpty(art.versionGroup) ? "solo:" + art.relativePath : "group:" + art.versionGroup;
                VersionGroup group;
                if (!map.TryGetValue(key, out group))
                {
                    group = new VersionGroup { Key = key };
                    map[key] = group;
                    groups.Add(group);
                }
                group.Items.Add(art);
            }

            foreach (VersionGroup group in groups)
            {
                group.Items.Sort((a, b) =>
                {
                    int cmp = a.versionNumber.CompareTo(b.versionNumber);
                    if (cmp != 0) return cmp;
                    return a.timestamp.CompareTo(b.timestamp);
                });
            }
            return groups;
        }

        private ArtData PickVersionForGroup(VersionGroup group)
        {
            if (group == null || group.Items.Count == 0) return null;
            string chosenPath;
            if (selectedVersionByGroup.TryGetValue(group.Key, out chosenPath) && !string.IsNullOrEmpty(chosenPath))
            {
                ArtData chosen = group.Items.Find(a => a.relativePath == chosenPath);
                if (chosen != null) return chosen;
            }
            if (!string.IsNullOrEmpty(currentActivePath))
            {
                ArtData active = group.Items.Find(a => a.relativePath == currentActivePath);
                if (active != null) return active;
            }
            return group.Items[group.Items.Count - 1];
        }

        private void DrawGalleryGrid(Rect rect)
        {
            float topBarHeight = 44f;
            Rect topBarRect = new Rect(rect.x, rect.y + 2f, rect.width, 30f);

            if (selectedPawn != null)
            {
                string pawnLabel = selectedPawn.Name != null ? selectedPawn.Name.ToStringShort : selectedPawn.def.label;
                string btnLabel = "RAV_Gallery_CreateNew".Translate(pawnLabel);
                Rect createRect = new Rect(topBarRect.x, topBarRect.y, Mathf.Min(360f, topBarRect.width - 158f), topBarRect.height);
                Rect layoutRect = new Rect(topBarRect.xMax - 150f, topBarRect.y, 150f, topBarRect.height);
                if (RAVTheme.ButtonText(createRect, btnLabel, true, true, GameFont.Tiny)) Find.WindowStack.Add(new Window_ArtCreator(selectedPawn));
                if (RAVTheme.ButtonText(layoutRect, "RAV_Layout_OpenButton".Translate(), false, true, GameFont.Tiny))
                    Find.WindowStack.Add(new Window_PortraitLayout(selectedPawn));
            }
            else
            {
                RAVTheme.Label(topBarRect, "RAV_Gallery_SelectPawn".Translate().ToString(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            }

            Rect gridRect = new Rect(rect.x, rect.y + topBarHeight, rect.width, rect.height - topBarHeight);
            if (currentGallery == null || currentGallery.Count == 0)
            {
                RAVTheme.Card(gridRect, false, false);
                RAVTheme.Label(gridRect, "RAV_Gallery_NoArt".Translate().ToString(), GameFont.Medium, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
                return;
            }

            List<VersionGroup> groups = BuildVersionGroups();
            float cellGap = 16f;
            float minCardWidth = 188f;
            int columns = Mathf.Max(1, Mathf.FloorToInt((gridRect.width - 8f + cellGap) / (minCardWidth + cellGap)));
            float cardWidth = (gridRect.width - 8f - (columns - 1) * cellGap) / columns;
            float cellHeight = cardWidth + 132f;
            int rows = Mathf.CeilToInt((float)groups.Count / columns);
            Rect viewRect = new Rect(0f, 0f, gridRect.width - 16f, rows * cellHeight);

            Widgets.BeginScrollView(gridRect, ref scrollPosRight, viewRect);
            for (int i = 0; i < groups.Count; i++)
            {
                VersionGroup group = groups[i];
                ArtData selectedArt = PickVersionForGroup(group);
                if (selectedArt == null) continue;
                int col = i % columns;
                int row = i / columns;
                Rect cellRect = new Rect(col * (cardWidth + cellGap) + 4f, row * cellHeight + 4f, cardWidth, cardWidth + 124f);
                DrawArtCell(cellRect, group, selectedArt);
            }
            Widgets.EndScrollView();
        }

        private void DrawArtCell(Rect rect, VersionGroup group, ArtData art)
        {
            ArtData selectedArt = art;
            bool hover = Mouse.IsOver(rect);
            bool isActive = (art.relativePath == currentActivePath);

            Texture2D tex = null;
            if (textureCache.ContainsKey(art.relativePath)) tex = textureCache[art.relativePath];
            else { tex = ArtFileSystem.LoadTextureFromDisk(art.relativePath); if (tex != null) textureCache[art.relativePath] = tex; }

            Rect frameRect = new Rect(rect.x, rect.y, rect.width, rect.width);
            Rect imgRect = RAVTheme.Frame(frameRect, 9f);
            RAVTheme.Fill(imgRect, RAVTheme.ThumbBg);

            if (tex != null)
            {
                Widgets.DrawTextureFitted(imgRect, tex, 1f);
                if (Widgets.ButtonInvisible(imgRect))
                {
                    string relPath = art.relativePath;
                    Find.WindowStack.Add(new Dialog_ShowImage(tex, art, selectedPawn, (newTex) =>
                    {
                        if (newTex != null && !string.IsNullOrEmpty(relPath))
                        {
                            ArtFileSystem.OverwriteTexture(relPath, newTex);
                            textureCache[relPath] = newTex;
                        }
                    }));
                }
            }
            else
            {
                RAVTheme.Label(imgRect, "RAV_Gallery_FileLost".Translate().ToString(), GameFont.Tiny, RAVTheme.Danger, TextAnchor.MiddleCenter);
            }

            if (isActive)
            {
                RAVTheme.Outline(frameRect, RAVTheme.Accent, 2f);
                RAVTheme.Badge(new Rect(frameRect.xMax - 66f, frameRect.y + 8f, 58f, 20f), "RAV_Gallery_Active".Translate().ToString(), RAVTheme.Accent, RAVTheme.Mat);
            }

            if (art.isMemorial)
            {
                RAVTheme.Badge(new Rect(frameRect.x + 8f, frameRect.y + 8f, 58f, 20f), "RAV_ArtCreator_Memorial".Translate().ToString(), RAVTheme.InkSoft, RAVTheme.Mat);
            }

            if (group.Items.Count > 1)
            {
                int versionNum = art.versionNumber > 0 ? art.versionNumber : group.Items.IndexOf(art) + 1;
                RAVTheme.Badge(new Rect(frameRect.xMax - 72f, frameRect.yMax - 28f, 64f, 20f),
                    "RAV_Gallery_VersionBadge".Translate(versionNum, group.Items.Count), RAVTheme.InkSoft, RAVTheme.Mat);
            }

            float titleY = frameRect.yMax + 8f;
            RAVTheme.Label(new Rect(rect.x + 2f, titleY, rect.width - 4f, 20f), art.title ?? "", GameFont.Tiny, RAVTheme.Ink, TextAnchor.MiddleLeft);
            RAVTheme.Label(new Rect(rect.x + 2f, titleY + 18f, rect.width - 4f, 16f),
                string.IsNullOrEmpty(art.model) ? "" : art.model, GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);

            float versionRowY = titleY + 34f;
            if (group.Items.Count > 1)
            {
                float pillGap = 3f;
                int count = group.Items.Count;
                float pillW = Mathf.Min(46f, (rect.width - 4f - (count - 1) * pillGap) / count);
                for (int i = 0; i < count; i++)
                {
                    ArtData item = group.Items[i];
                    int versionNum = item.versionNumber > 0 ? item.versionNumber : i + 1;
                    Rect pillRect = new Rect(rect.x + 2f + i * (pillW + pillGap), versionRowY, pillW, 22f);
                    if (RAVTheme.Pill(pillRect, "RAV_Gallery_VersionShort".Translate(versionNum), item == selectedArt))
                        selectedVersionByGroup[group.Key] = item.relativePath;
                }
            }

            float btnY = versionRowY + 26f;
            float gap = 4f;
            float third = (rect.width - 4f - gap * 2f) / 3f;
            Rect activeRect = new Rect(rect.x + 2f, btnY, third, 26f);
            Rect stateRect = new Rect(activeRect.xMax + gap, btnY, third, 26f);
            Rect deleteRect = new Rect(stateRect.xMax + gap, btnY, third, 26f);

            if (isActive)
            {
                RAVTheme.Fill(activeRect, RAVTheme.AccentSoft);
                RAVTheme.Outline(activeRect, RAVTheme.Accent, 1f);
                RAVTheme.Label(activeRect, "RAV_Gallery_InUse".Translate().ToString(), GameFont.Tiny, RAVTheme.Accent, TextAnchor.MiddleCenter);
            }
            else if (RAVTheme.ButtonText(activeRect, "RAV_Gallery_SetActive".Translate(), false, true, GameFont.Tiny))
            {
                dataStore.SetActivePortrait(selectedPawn.ThingID, selectedArt.relativePath);
                currentActivePath = selectedArt.relativePath;
                selectedVersionByGroup[group.Key] = selectedArt.relativePath;
                Messages.Message("RAV_Gallery_PortraitUpdated".Translate(), MessageTypeDefOf.TaskCompletion);
            }

            if (PawnPortraitTypeHelper.CanAIGenerate(selectedPawn))
            {
                if (RAVTheme.ButtonText(stateRect, "RAV_Gallery_SetState".Translate(), false, true, GameFont.Tiny)) OpenStateMenu(selectedArt);
            }

            if (RAVTheme.ButtonText(deleteRect, "RAV_Gallery_Delete".Translate(), false, true, GameFont.Tiny)) DeleteArt(selectedArt);

            if (hover) RAVTheme.Outline(frameRect, RAVTheme.Accent, 2f);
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

            opts.Add(new FloatMenuOption("RAV_State_AssignExisting".Translate(), () =>
            {
                List<FloatMenuOption> assignOpts = new List<FloatMenuOption>();
                foreach (PortraitState st in System.Enum.GetValues(typeof(PortraitState)))
                {
                    PortraitState state = st;
                    bool assigned = dataStore.GetStatesFor(selectedPawn.ThingID, art.relativePath).Contains(state);
                    string label = (assigned ? "● " : "") + PortraitStateHelper.GetStateLabelKey(state).Translate();
                    assignOpts.Add(new FloatMenuOption(label, () =>
                    {
                        dataStore.SetStatePortrait(selectedPawn.ThingID, state, art.relativePath);
                        PortraitStateHelper.ClearStateCache();
                        Messages.Message("RAV_Gallery_PortraitUpdated".Translate(), MessageTypeDefOf.TaskCompletion);
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(assignOpts));
            }));

            opts.Add(new FloatMenuOption("RAV_State_ClearAll".Translate(), () =>
            {
                dataStore.ClearAllStatesFor(selectedPawn.ThingID);
                PortraitStateHelper.ClearStateCache();
            }));
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        private void DeleteArt(ArtData art)
        {
            if (textureCache.ContainsKey(art.relativePath)) { UnityEngine.Object.Destroy(textureCache[art.relativePath]); textureCache.Remove(art.relativePath); }
            string fullPath = Path.Combine(ArtFileSystem.GetActualSaveDir(), art.relativePath);
            if (File.Exists(fullPath)) { try { File.Delete(fullPath); } catch { } }

            Find.World.GetComponent<ArtDataStore>().RemoveArt(art);
            List<string> staleGroupKeys = new List<string>();
            foreach (KeyValuePair<string, string> kv in selectedVersionByGroup)
            {
                if (kv.Value == art.relativePath) staleGroupKeys.Add(kv.Key);
            }
            foreach (string key in staleGroupKeys) selectedVersionByGroup.Remove(key);
            RefreshData();
        }
    }
}
