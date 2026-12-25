using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Verse;

namespace RimAiVinci
{
    /// <summary>
    /// 提示词词典存储：把游戏内中文标签替换成具体的英文视觉画面描述。
    /// 保存在 RimAiVinci 用户数据目录的 PromptDictionary.txt，跨存档共享，工坊更新不会覆盖。
    /// 格式：原词 = 英文视觉画面描述，# 开头为注释。匹配最长词优先，单次扫描不级联替换。
    /// </summary>
    public static class PromptDictionaryStore
    {
        private static readonly object syncLock = new object();
        private static List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();
        private static bool loaded = false;

        public static string StorePath
        {
            get { return Path.Combine(ArtFileSystem.GetActualSaveDir(), "PromptDictionary.txt"); }
        }

        private static readonly string[] BuiltInLines = new string[]
        {
            // 原版常用物品、服装、武器与家具
            "草药 = small dark-green herbal medicine packet with a green cross emblem (herbal medicine)",
            "医药 = white-and-teal rounded medical kit with a white cross (medicine)",
            "餐盘 = simple cooked meal on a rectangular tray with a bowl and spoon (simple meal)",
            "奢侈餐 = fine cooked meal with meat and colorful vegetables on a white plate (fine meal)",
            "包装生存食品 = brown sealed survival ration pack with a small label (packaged survival meal)",
            "啤酒 = brown glass beer bottle with cream label (beer)",
            "巧克力 = small brown piece of chocolate bar (chocolate)",
            "木床 = simple brown wooden single bed with a pale mattress and pillow (wooden bed)",
            "研究台 = plain wooden research table with papers and small instruments (simple research bench)",
            "工作台 = simple brown wooden crafting workbench with hand tools (crafting table)",
            "灶台 = rustic grey stone-and-metal cooking stove with a pot (fueled stove)",
            "屠宰台 = long stainless steel butcher table with a cutting board and cleaver (butcher table)",
            "裁缝台 = wooden hand tailor bench with cloth rolls and a sewing kit (hand tailor bench)",
            "锻造台 = dark grey fueled smithy with an anvil and orange forge glow (fueled smithy)",
            "机械加工台 = dark teal-grey metal machining workbench with tools and drawers (machining table)",
            "蓄电池 = two grey rectangular battery cells in a dark frame (battery)",
            "太阳能板 = pair of blue photovoltaic solar panels in a silver frame (solar generator)",
            "风力发电机 = horizontal grey wind turbine on a pale mast (wind turbine)",
            "地热发电机 = large grey metal geothermal generator with vents and an orange center panel (geothermal generator)",
            "篝火 = small pile of brown logs with yellow-orange flames (campfire)",
            "火把 = upright brown wooden torch with a small orange flame (torch lamp)",
            "餐桌 = brown wooden rectangular dining table (dining table)",
            "椅子 = simple brown wooden chair (wooden dining chair)",
            "储物架 = simple wooden shelf unit with open planks (shelf)",
            "玻璃钢 = tilted blue-grey metallic armor plate (plasteel)",
            "钢铁 = dull grey angular metal chunk (steel)",
            "黄金 = bright yellow-gold metal nugget (gold)",
            "白银 = small pale silver-grey metal nugget (silver)",
            "零件 = small dark grey mechanical component with gears and bolts (mechanical component)",
            "高级零部件 = dark grey advanced machinery module with pipes and a round central component (advanced component)",
            "翡翠 = two rounded green jade stones (jade)",
            "铀 = dark charcoal-grey mineral rock chunk (uranium)",
            "布 = folded off-white woven cloth sheet (cloth)",
            "皮革 = stack of folded tan-brown animal leather sheets (leather)",
            "机械体 = white-and-grey humanoid mechanoid machine with a smooth faceplate (mechanoid)",
            "护甲 = generic grey metal body armor chest piece (armor)",
            "头盔 = generic grey metal combat helmet (helmet)",
            "大衣 = long grey-brown overcoat (long coat)",
            "夹克 = white-and-grey zip-up jacket with dark collar and stitching (jacket)",
            "衬衫 = white collared button-down shirt (button-down shirt)",
            "裤子 = white-and-light-grey trousers (pants)",
            "靴子 = pair of brown leather boots (boots)",
            "帽子 = simple brown cloth hat (hat)",
            "背包 = tan canvas backpack with straps (backpack)",
            "防弹背心 = white-and-grey sleeveless armored vest with chest plates (flak vest)",
            "防弹头盔 = rounded white-and-grey combat helmet with chin strap (flak helmet)",
            "风雪大衣 = white parka with fur-trimmed hood (parka)",
            "部落装 = ragged cream-white one-shoulder tribal tunic (tribalwear)",
            "连衣裙 = simple grey-white long dress (dress)",
            "长袍 = white long flowing robe with a dark hood opening (robe)",
            "板甲 = white-and-grey segmented plate armor with helmet (plate armor)",
            "动力装甲 = bulky white-and-grey powered armor suit with large shoulder plates (power armor)",
            "海军装甲 = white-and-grey heavy powered marine armor with dark joint sections (marine armor)",
            "毛皮大衣 = bulky pale grey-and-white heavy fur coat with thick collar (heavy fur coat)",
            "皮革大衣 = long tan-brown leather duster coat (leather duster)",
            "步枪 = wooden-and-grey assault rifle (assault rifle)",
            "手枪 = compact silver-grey revolver with brown grip (revolver)",
            "霰弹枪 = compact tan-and-brown pump shotgun (scattergun)",
            "狙击步枪 = long dark-grey bolt-action sniper rifle with scope (sniper rifle)",
            "冲锋枪 = compact dark grey submachine gun with short barrel (submachine gun)",
            "轻机枪 = brown-stocked light machine gun with bipod and long barrel (LMG)",
            "重机枪 = bulky dark grey heavy machine gun with long barrel and ammo box (heavy machine gun)",
            "榴弹发射器 = short wide-barreled olive-grey grenade launcher (grenade launcher)",
            "火箭筒 = long olive-green rocket launcher tube with shoulder grip (rocket launcher)",
            "手榴弹 = small dark green fragmentation hand grenade (frag grenade)",
            "燃烧瓶 = burning rag molotov bottle with bright orange flames (molotov cocktail)",
            "剑 = straight silver double-edged sword with brown grip (sword)",
            "刀 = short silver kitchen knife with brown handle (knife)",
            "弓 = curved brown wooden bow with pale string (bow)",
            "盾牌 = round wooden shield with grey metal rim and boss (shield)",
            "长矛 = long brown wooden spear with silver metal tip (spear)",
            "钉头锤 = dark grey metal mace with a spiked round head (mace)",
            "棍棒 = pale wooden club thick at one end (club)",
            "战斧 = brown-handled war axe with a silver-white blade (axe)",
            "大剑 = long broad silver greatsword with wrapped brown hilt (greatsword)",
            // Royalty 皇权
            "便携护盾背包 = olive-green cylindrical shield backpack with grey straps (low-shield pack)",
            "跳跃背包 = white-and-grey jetpack with two round side thrusters (jump pack)",
            "灵质头套 = white skullcap with grey ear pieces (eltex skullcap)",
            "灵质头盔 = white open-face helmet with dark grey cheek guards (eltex helmet)",
            "灵质长袍 = white long robe with dark grey shoulder patterns (eltex robe)",
            "灵质衬衫 = white shirt with grey collar and dark central panel (eltex shirt)",
            "灵质马甲 = white thin vest with grey side panels and dark center strip (eltex vest)",
            "贝雷帽 = white soft flat beret (beret)",
            "冠冕 = small white-and-silver pointed coronet with dark gems (coronet)",
            "皇冠 = silver-white metal crown with tall points and dark bands (crown)",
            "星尘皇冠 = large ornate white-silver crown with sweeping curved crests (stellic crown)",
            "高顶礼帽 = white tall top hat with a dark band (top hat)",
            "皇家长袍 = white-and-grey long robe with a broad shoulder mantle (prestige robe)",
            "贵族马甲 = white formal vest with dark trim and buttons (formal vest)",
            "骑士装甲 = bulky white-and-grey heavy cataphract powered armor with layered plates (cataphract armor)",
            "凤凰装甲 = heavy white-and-black armor with orange-gold wing-shaped shoulder plates (phoenix armor)",
            "圣装骑士装甲 = bulky white-and-gold heavy powered armor with enclosed helmet (prestige cataphract armor)",
            "骑士头盔 = heavy white-and-grey cataphract armored helmet with narrow visor (cataphract helmet)",
            "圣装骑士头盔 = white-and-gold heavy armored helmet with gold side crests (prestige cataphract helmet)",
            "飞蝗装甲 = white-and-black recon armor with gold wing-shaped side plates (locust armor)",
            "掷弹装甲 = white heavy armor with a shoulder-mounted grenade launcher pod (grenadier armor)",
            "单分子剑 = long straight white-silver crystalline sword with a pale blue edge (monosword)",
            "等离子剑 = grey sword with a glowing bright orange blade (plasmasword)",
            "宙斯锤 = large grey warhammer with a cyan-blue glowing capacitor head (zeushammer)",
            "灵质权杖 = long grey staff with circular rings and a pale blue crystal tip (eltex staff)",
            "微光火盆 = dark metal round brazier with red embers and a glowing ring (darklight brazier)",
            "宏伟宝座 = large white-and-gold ornate throne with tall golden backrest (grand meditation throne)",
            "护盾核心 = olive-green cylindrical shield core with grey base (shield core)",
            "仙树 = graceful tree with smooth warm-brown bark and long iridescent shimmering leaves (anima tree)",
            "灵草 = patch of pale green grass glowing with faint blue-purple bioluminescence (anima grass)",
            // Ideology 文化
            "头巾 = white circular wrapped headband (broadwrap)",
            "奴隶项圈 = grey metal collar with a small rectangular lock box (slave collar)",
            "睡帽 = white soft floppy sleeping cap (flophat)",
            "裹头巾 = white wrapped turban headscarf (headwrap)",
            "毛皮帽 = white-and-grey thick fur cap with bushy tail (tailcap)",
            "假面 = white stylized smiling face mask (visage mask)",
            "眼罩 = white cloth strip blindfold (blindfold)",
            "荆棘皇冠 = white-silver crown with tall inward-pointing spikes (torture crown)",
            "宏伟祭坛 = white rectangular altar platform with central grey inset (grand altar)",
            "微光火把 = small brown wooden torch with a dim orange ember (darktorch)",
            "圣诞树 = green decorated Christmas tree with red and gold ornaments and a yellow star (christmas tree)",
            "母树 = large twisted ancient tree with thick brown roots and a dense dark-green canopy (Gauranlen tree)",
            // Biotech 生物科技
            "儿童头盔 = small white rounded child helmet (kid helmet)",
            "儿童风雪大衣 = small white-and-grey fur-trimmed child parka (kid parka)",
            "儿童衬衫 = small white child shirt with grey collar (kid shirt)",
            "儿童裤子 = small white child pants (kid pants)",
            "儿童部落装 = small white ragged one-shoulder child tribal garment (kid tribalwear)",
            "防毒面具 = dark grey-and-black gas mask with a round filter canister (gas mask)",
            "机械领主头盔 = white-and-grey high-tech helmet with black faceplate and circular nodes (mechlord helmet)",
            "机械领主装甲 = white-and-dark-grey power armor with dark chest plate and white shoulder guards (mechlord suit)",
            "重型护盾装置 = white bulky mechanoid shield backpack with grey straps (heavy shield unit)",
            "带宽背包 = grey-and-white rectangular backpack with antenna and black panel (bandwidth pack)",
            "机械指挥官头盔 = white-and-grey helmet with three dark circular sensor lenses (mechcommander helmet)",
            "火焰弓 = curved brown wooden bow with white string (flamebow)",
            "毒气弹发射器 = bulky grey-green launcher with yellow-green canister and green tank (toxbomb launcher)",
            "迷你霰弹枪 = small compact grey-and-brown pistol-grip shotgun (mini-shotgun)",
            "死眠扩容血清 = grey medical injector canister with a red cross (deathrest capacity serum)",
            "纳米结构芯片 = grey rectangular microchip with a cyan-blue glowing circular core (nano structuring chip)",
            "能量汇聚芯片 = grey-and-white chip with a dark central square and cyan glowing edges (powerfocus chip)",
            "同步信号芯片 = white-and-grey rectangular chip with cyan-blue signal bars (signal chip)",
            "次生核心 = round dark grey mechanical core with a pale blue-white segmented ring (subcore)",
            "基因组 = grey cylindrical capsule with a blue band and glowing cyan strip (genepack)",
            // Anomaly 异象
            "仪式兜帽 = white hooded mask with dark hollow eye holes (ceremonial hood)",
            "仪式面具 = white horned skull-like mask with black eye sockets and jagged teeth (ritual mask)",
            "死灵背包 = dark grey-black backpack with a hood-like top and red central glow (deadlife pack)",
            "眩光背包 = dark grey rounded backpack with an orange-red glowing lens (disruptor flare pack)",
            "炮塔背包 = small grey-and-tan utility backpack with straps (turret pack)",
            "实验服 = white knee-length lab coat with high collar and large pockets (lab coat)",
            "强力血清 = amber-yellow medical injector with dark end caps (juggernaut serum)",
            "钢血血清 = rust-brown medical injector syringe (metalblood serum)",
            "虚空视界血清 = dark grey-black medical injector with pale grey tip (voidsight serum)",
            "食尸鬼复活血清 = grey medical injector with brown top (ghoul resurrection serum)",
            "死灵胶囊 = black-and-dark-grey cylindrical artillery canister (deadlife capsule)",
            "活铁发电机 = large grey industrial generator with vertical tanks and central panel (bioferrite generator)",
            "虚空巨石 = tall dark grey-black monolith slab etched with writhing pale lines (void monolith)",
            // Odyssey 奥德赛
            "真空头盔 = white spherical space helmet with a dark visor ring (vacsuit helmet)",
            "真空服 = white bulky spacesuit torso with round dark neck opening (vacsuit)",
            "儿童真空服 = small white child spacesuit (kid vacsuit)",
            "猎手背包 = grey backpack with red triangular indicator and straps (hunter pack)",
            "地狱猫步枪 = black-and-grey assault rifle with brown stock and red canister (hellcat rifle)",
            "焚烬者喷射器 = bulky dark grey flamethrower with red-orange fuel tank and nozzle (incinerator)",
            "逆重核心 = round white-silver mechanical core with a cyan glowing center (gravcore)",
            "逆重核心能量电池 = blue-cyan glowing cylindrical energy battery with white rim (gravcore power cell)",
            "逆重飞船护盾发生器 = large grey ribbed spherical shield generator with circular top opening (gravship shield generator)",
            "助驾核心 = dark grey square computer core with a teal-green circular light (pilot subpersona core)",
            "源壤古树 = leafy tree with pale yellow-green foliage and gnarled yellow-brown trunk (archean tree)",
            "特化突击步枪 = wooden-and-grey assault rifle with custom wrapped parts and dark metal accents (unique assault rifle)",
            "特化巨弓 = large ornate dark wood greatbow with custom bindings and metal fittings (unique greatbow)",
            // 原版与DLC官方词条（中文名取官方简中标签，英文取游戏内英文标签）
            // Core
            // ThingDefs_Buildings\Buildings_Art.xml
            "宏伟雕塑 = large pale stone sculpture on a pedestal, towering room-center artwork (grand sculpture)",
            "大雕塑 = person-sized pale stone carved sculpture on a base (large sculpture)",
            "小雕塑 = small pale stone carved bust or torso sculpture (small sculpture)",
            "雪人 = small white snowman wearing a black hat (snowman)",
            // ThingDefs_Buildings\Buildings_Exotic.xml
            "飞船部件（枯萎） = olive-green cylindrical crashed ship part with pipes and spikes (ship part defoliator)",
            "飞船部件（灵质） = olive-green rounded cylindrical crashed ship part (ship part psychic droner)",
            "飞船残骸 = charred grey-brown angular piece of crashed spacecraft debris (ship chunk)",
            "帝国穿梭机 = white shuttle with black cockpit windows and rectangular hull (imperial shuttle)",
            "坠毁的帝国穿梭机 = damaged white-and-grey crashed shuttle wreck with broken panels (crashed shuttle)",
            // ThingDefs_Buildings\Buildings_Furniture.xml
            "动物床铺 = white fluffy square animal bed with raised edges (animal bed)",
            "动物睡眠箱 = grey square animal sleeping box with recessed center (animal sleeping box)",
            "动物睡眠点 = dark square outlined animal sleeping spot marker (animal sleeping spot)",
            "扶手椅 = white cushioned armchair (armchair)",
            "单人床 = grey single bed with white pillow and blanket (bed)",
            "睡袋 = grey rolled sleeping bag (bedroll)",
            "双人睡袋 = wide grey double sleeping bag with pillow areas (double bedroll)",
            "书柜 = dark-framed bookcase with white shelves (bookcase)",
            "小书柜 = small dark-framed bookcase with white shelves (small bookcase)",
            "沙发 = white cushioned two-seat sofa (couch)",
            "餐椅 = white dining chair with rounded back (dining chair)",
            "双人床 = grey double bed with two white pillows (double bed)",
            "双人睡眠点 = dark grey square double sleeping spot marker (double sleeping spot)",
            "矮柜 = white-and-grey chest of drawers (dresser)",
            "床头柜 = small grey-and-white bedside table with drawer (end table)",
            "泛光灯 = grey T-shaped floodlight stand with two white lamps (flood light)",
            "医疗床 = grey hospital bed with white pillow and side rails (hospital bed)",
            "花盆 = round white plant pot with brown soil (plant pot)",
            "豪华双人床 = grey double bed with gold trim and yellow-gold frame (royal bed)",
            "物品架 = dark-framed shelf with two white shelf units (shelf)",
            "小物品架 = small dark-framed shelf with white shelf unit (small shelf)",
            "睡眠点 = dark grey square outlined sleeping spot marker (sleeping spot)",
            "落地灯 = white round-shaded floor lamp with thin stand (standing lamp)",
            "凳子 = small white-and-grey stool (stool)",
            "太阳灯 = glowing yellow-white round sun lamp on a grey base (sun lamp)",
            "桌子（1x2） = white rectangular table (table 1x2)",
            "桌子（2x2） = white square table (table 2x2)",
            "桌子（2x4） = white wide rectangular table (table 2x4)",
            "桌子（3x3） = white large square table (table 3x3)",
            "壁挂火把 = orange-yellow flaming wall torch on a dark bracket (wall torch lamp)",
            "壁灯 = small white oval wall lamp on a dark base (wall lamp)",
            // ThingDefs_Buildings\Buildings_Joy.xml
            "台球桌 = green-felt billiards table with brown wooden rails and balls (billiards table)",
            "象棋桌 = white-and-black checkered chess table on a dark pedestal (chess table)",
            "平板电视 = wide black flat-screen television with dark grey frame (flatscreen television)",
            "皇家博弈棋 = black-and-white patterned Game-of-Ur board with pieces (Game-of-Ur board)",
            "投石圈 = white hoop ring mounted on a small stand (hoopstone ring)",
            "马蹄钉 = white vertical horseshoe pin on a ground base (horseshoes pin)",
            "巨屏电视 = very wide black megascreen television (megascreen television)",
            "扑克桌 = green oval poker table with cards and chips (poker table)",
            "望远镜 = dark grey telescope on a tripod (telescope)",
            "显像管电视 = old brown boxy CRT tube television (tube television)",
            // ThingDefs_Buildings\Buildings_Mech.xml
            "燃烧的能量电池 = small blue-grey oval burning power cell with white glow (burning power cell)",
            "机械节点 = round olive-grey mech node with a glowing pale green ring (mech node)",
            "小型射弹枪 = small grey-white pointed mini-slugger gun barrel (mini-slugger)",
            "小型射弹炮塔 = round grey-white mini-slugger turret base with dark opening (mini-slugger turret)",
            // ThingDefs_Buildings\Buildings_Mech_Turrets.xml
            "自动迫击炮 = tan-and-olive mortar tube on a mount (auto-mortar)",
            "轻型电荷冲击炮 = grey-tan hand-held blaster with blue glowing barrels (light charge blaster)",
            "自动电荷冲击炮塔 = large grey-green armored turret base with dark round center (auto charge turret)",
            "自动地狱火加农炮塔 = grey-green armored turret base with dark round opening (auto inferno turret)",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "远古低温休眠舱 = grey tall ancient cryptosleep pod with yellow-green display and gold trim (ancient cryptosleep casket)",
            "远行队牵引点 = dark olive square caravan hitching spot marker with green ring (caravan hitching spot)",
            "离洞绳 = thin rope ladder descending into a dark cave shaft (cave exit)",
            "通讯台 = grey metal comms console desk with two screens and antennas (comms console)",
            "低温休眠舱 = grey futuristic cryptosleep sarcophagus pod with rounded top and glass window (cryptosleep casket)",
            "延迟触发器 = small dark grey square delayed trigger device (delayed effect spawner)",
            "卵箱 = white square egg box with nest material (egg box)",
            "泡沫灭火器 = small grey cylindrical firefoam canister with orange top nozzle (firefoam popper)",
            "坟墓 = brown wooden cross grave marker with dirt mound (grave)",
            "地质扫描仪 = grey-blue domed ground-penetrating scanner with four supports (ground-penetrating scanner)",
            "远距离矿物扫描仪 = grey radar satellite dish mineral scanner on a base (long-range mineral scanner)",
            "婚礼举办点 = dark brown outlined rectangular marriage ceremony spot (marriage spot)",
            "排水泵 = small blue-grey cylindrical moisture pump on a base (moisture pump)",
            "多元分析仪 = large grey multi-analyzer machine with blue-white panels and green glowing tubes (multi-analyzer)",
            "轨道交易信标 = grey tripod orbital trade beacon with round antenna dish (orbital trade beacon)",
            "聚会举办点 = dark grey square party spot marker (party spot)",
            "畜栏标牌 = grey post with a white cross-shaped pen sign (pen marker)",
            "运输舱发射器 = brown-bronze rectangular pod launcher pad with mechanical details (pod launcher)",
            "棺材 = ornate brown-and-grey rectangular sarcophagus with pale lid panel (sarcophagus)",
            "宏伟石碑 = white stone grand stele with stepped pediment and carved grooves (grand stele)",
            "大型石碑 = tall thick grey stone slab stele with carved inscriptions (large stele)",
            "工具柜 = tall grey metal tool cabinet with blue panels (tool cabinet)",
            "运输舱 = white-and-grey rounded transport drop pod with dark hatch (transport pod)",
            "生命体征监测仪 = grey-blue boxy vitals monitor on a stand with screen (vitals monitor)",
            // ThingDefs_Buildings\Buildings_MusicalInstruments.xml
            "未完成的乐器 = white unfinished wooden musical instrument frame (unfinished musical instrument)",
            // ThingDefs_Buildings\Buildings_Power.xml
            "化合燃料发电机 = grey-green cylindrical chemfuel generator with red fuel tank and pipe (chemfuel powered generator)",
            "隐藏电缆 = thin dark grey hidden power conduit cables laid in a grid (hidden conduit)",
            "电缆 = grey metal power conduit strips laid in a grid pattern (power conduit)",
            "电力开关 = small grey cross-shaped power switch box with blue center (power switch)",
            "水轮发电机 = brown wooden waterwheel on a grey frame with flowing water (watermill generator)",
            "防水电缆 = dark blue-grey waterproof conduit strips in a grid pattern (waterproof conduit)",
            "木柴发电机 = grey-green cylindrical wood-fired generator with a wood log box (wood-fired generator)",
            // ThingDefs_Buildings\Buildings_Production.xml
            "精炼设备 = grey metal biofuel refinery with copper pipes and round tanks (biofuel refinery)",
            "酿造台 = long brown brewing vat with green-brown wort containers (brewery)",
            "屠宰点 = dark brown square butcher spot outline marker (butcher spot)",
            "手工加工点 = brown square crafting spot outline marker (crafting spot)",
            "深钻井 = grey vertical cylindrical deep drill rig on a base (deep drill)",
            "药物实验台 = white-and-grey drug lab bench with glassware and colored bottles (drug lab)",
            "火化炉（电力） = large white-grey electric crematorium furnace with dark front opening (electric crematorium)",
            "熔炼器（电力） = grey electric smelter furnace with orange glowing molten metal (electric smelter)",
            "锻造台（电力） = dark grey electric smithing bench with anvil and orange forge glow (electric smithy)",
            "炉灶（电力） = white-and-grey electric stove with burners and pots (electric stove)",
            "裁缝台（电力） = white-and-grey electric tailor bench with sewing machine and red thread spool (electric tailor bench)",
            "精密装配台 = long grey-and-white fabrication bench with tools and shelves (fabrication bench)",
            "发酵桶 = brown wooden fermenting barrel with metal bands (fermenting barrel)",
            "锻造台（燃料） = grey-black fueled smithing bench with anvil and orange forge (fueled smithy)",
            "炉灶（燃料） = grey fueled stove with pots on a cooktop (fueled stove)",
            "裁缝台（手工） = grey-and-white hand tailor bench with red thread and tools (hand tailor bench)",
            "高级研究台 = white-and-grey hi-tech research bench with computers and screens (hi-tech research bench)",
            "进料口 = grey metal cylindrical hopper container (hopper)",
            "水栽培植物盆 = long grey hydroponics tray with green-blue water channels (hydroponics basin)",
            "营养膏合成机 = large grey-green nutrient paste dispenser with dark bottom opening and grey tank (nutrient paste dispenser)",
            "基础研究台 = simple white research table with papers and instruments (simple research bench)",
            "艺创台 = white art bench with sculpting tools and small statues (art bench)",
            "切石桌 = white stonecutter table with stone blocks saw and chisels (stonecutter's table)",
            // ThingDefs_Buildings\Buildings_Security.xml
            "路障 = white-and-grey diagonal barricade block pattern (barricade)",
            "沙袋 = stacked white-and-cream sandbags in a grid pattern (sandbags)",
            "简易反粒子弹头陷阱 = small green-grey IED antigrain trap box with yellow-red indicator (IED antigrain warhead trap)",
            "简易EMP陷阱 = grey IED EMP trap box with small blue-yellow canisters (IED EMP trap)",
            "简易泡沫灭火陷阱 = grey-and-white IED firefoam trap box with small canisters (IED firefoam trap)",
            "简易炸弹陷阱 = grey-and-yellow IED high-explosive trap box (IED trap)",
            "简易燃烧陷阱 = grey-and-orange IED incendiary trap box (IED incendiary trap)",
            "简易烟雾陷阱 = grey IED smoke trap box with dark canister (IED smoke trap)",
            "尖刺陷阱 = white-framed square spike trap with dark spikes (spike trap)",
            // ThingDefs_Buildings\Buildings_Security_Turrets.xml
            "迫击炮 = olive-green metal mortar tube on a round base plate (mortar)",
            "自动加农炮 = grey-green multi-barrel autocannon on a mount (autocannon)",
            "小型机枪 = small grey-white mini-turret gun barrel on a mount (mini-turret gun)",
            "集群火箭发射器 = grey-and-red rectangular rocket pod with orange-red tubes (rocketswarm tube)",
            "泡沫喷射器 = small grey-and-white firefoam sprayer nozzle gun (foam sprayer)",
            "铀弹加农炮 = long dark grey uranium slug cannon barrel on a mount (uranium slug cannon)",
            "自动加农炮塔 = heavy grey-green multi-barrel autocannon turret on an armored base (autocannon turret)",
            "泡沫喷射塔 = grey stand with a three-way foam sprayer nozzle (foam turret)",
            "小型自动机枪塔 = small grey three-pronged mini-turret on a base (mini-turret)",
            "集群火箭发射塔 = large grey square rocketswarm launch platform in a dark frame (rocketswarm launcher)",
            "铀弹加农炮塔 = long dark grey heavy uranium slug cannon turret on a base (uranium slug turret)",
            // ThingDefs_Buildings\Buildings_Ship.xml
            "飞船结构梁 = grey horizontal ship structural beam with truss pattern (ship structural beam)",
            "飞船电脑核心 = square high-tech ship computer core with circular gold-green glowing center (ship computer core)",
            "飞船低温休眠舱 = white-and-grey futuristic cryptosleep casket pod with glass window and blue trim (ship cryptosleep casket)",
            "飞船推进器 = large grey-and-blue thruster engine nozzle with copper coils (ship engine)",
            "飞船反应堆 = large white-and-grey cylindrical reactor with glowing cyan core (ship reactor)",
            "集成传感器 = white-and-grey rounded sensor module dish with small antennas (sensor cluster)",
            // ThingDefs_Buildings\Buildings_Special.xml
            "无限反应釜 = green-and-grey cylindrical chemreactor tank with pipes and glass vials (infinite chemreactor)",
            "心灵放射器 = silver-white ornate psychic device on a pedestal with pale blue glowing crystal (psychic emanator)",
            "虚空电池 = blue-grey glowing cylindrical power cell with pale energy ring (vanometric power cell)",
            // ThingDefs_Buildings\Buildings_Structure.xml
            "帷幔 = grey-brown leather animal flap curtain hanging over a doorway (animal flap)",
            "自动门 = white-and-grey sliding autodoor panel with blue sensor strip (autodoor)",
            "支撑柱 = plain white-grey square support column pillar (column)",
            "栅栏 = brown wooden picket fence section (fence)",
            "栅栏门 = brown wooden fence gate with a latch (fence gate)",
            "豪华大门 = ornate white-and-gold double door with carved decorative panels (ornate door)",
            // ThingDefs_Buildings\Buildings_Temperature.xml
            "制冷机 = white-and-grey cooler box with blue vents and a fan grille (cooler)",
            "加热器 = white-and-grey heater unit with orange-red glowing vents (heater)",
            "蒸发制冷器 = small white-and-grey passive cooler box with woven sides (passive cooler)",
            "通风孔 = grey metal vent grille with horizontal slats (vent)",
            // ThingDefs_Items\Items_Exotic.xml
            "人格核心 = white-and-silver round AI core with glowing blue center (persona core)",
            "象牙 = curved pale ivory elephant tusk (elephant tusk)",
            "治愈机械液 = small glowing teal medical injector vial with luminous liquid (healer mech serum)",
            "复活机械液 = small glowing orange-amber medical injector vial (resurrector mech serum)",
            "科技核心 = silver-blue spherical tech core with glowing cyan circuitry (techprof subpersona core)",
            "敲击兽角 = long curved pale-cream horn with darker base (thrumbo horn)",
            // ThingDefs_Items\Items_Food.xml
            "粗饲料 = pile of small brown kibble pellets in a bowl (kibble)",
            "精致食物 = white plate of fine cooked meal with meat and colorful vegetables (fine meal)",
            "精致肉食 = plate of cooked meat with rich brown sauce and garnish (carnivore fine meal)",
            "精致素食 = plate of fine cooked vegetables and grains (vegetarian fine meal)",
            "奢侈食物 = ornate plate with lavish meat vegetables and fruit arrangement (lavish meal)",
            "奢侈肉食 = ornate plate with lavish cooked meats and garnishes (carnivore lavish meal)",
            "奢侈素食 = ornate plate with lavish colorful vegetables and fruit (vegetarian lavish meal)",
            "营养膏 = grey-white bowl of pale beige nutrient paste with a spoon (nutrient paste meal)",
            "简单食物 = white plate of simple cooked food with a spoon (simple meal)",
            "包装生存食物 = brown sealed survival ration pack with a small label (packaged survival meal)",
            "干肉饼 = small brown pressed pemmican cakes on a plate (pemmican)",
            // ThingDefs_Items\Items_Resource_AnimalProduct.xml
            "鹤鸵蛋（已受精） = large dark green-blue cassowary egg (cassowary egg, fertilized)",
            "鹤鸵蛋（未受精） = large dark green-blue cassowary egg (cassowary egg, unfertilized)",
            "鸡蛋（已受精） = small pale tan chicken egg (chicken egg, fertilized)",
            "鸡蛋（未受精） = small pale tan chicken egg (chicken egg, unfertilized)",
            "眼镜蛇蛋（已受精） = small white leathery cobra egg (cobra egg, fertilized)",
            "眼镜蛇蛋（未受精） = small white leathery cobra egg (cobra egg, unfertilized)",
            "鸭蛋（已受精） = small pale blue-green duck egg (duck egg, fertilized)",
            "鸭蛋（未受精） = small pale blue-green duck egg (duck egg, unfertilized)",
            "鸸鹋蛋（已受精） = large dark emerald-green emu egg (emu egg, fertilized)",
            "鸸鹋蛋（未受精） = large dark emerald-green emu egg (emu egg, unfertilized)",
            "鹅蛋（已受精） = medium white goose egg (goose egg, fertilized)",
            "鹅蛋（未受精） = medium white goose egg (goose egg, unfertilized)",
            "鬣蜥蛋（已受精） = small pale cream iguana egg (iguana egg, fertilized)",
            "鬣蜥蛋（未受精） = small pale cream iguana egg (iguana egg, unfertilized)",
            "鸵鸟蛋（已受精） = large cream-white ostrich egg (ostrich egg, fertilized)",
            "鸵鸟蛋（未受精） = large cream-white ostrich egg (ostrich egg, unfertilized)",
            "乌龟蛋（已受精） = small round white tortoise egg (tortoise egg, fertilized)",
            "乌龟蛋（未受精） = small round white tortoise egg (tortoise egg, unfertilized)",
            "火鸡蛋（已受精） = medium speckled tan turkey egg (turkey egg, fertilized)",
            "火鸡蛋（未受精） = medium speckled tan turkey egg (turkey egg, unfertilized)",
            "虫胶 = glossy amber-yellow jelly blob on a small dish (insect jelly)",
            "头颅 = pale yellowish-white human skull (skull)",
            // ThingDefs_Items\Items_Resource_Manufactured.xml
            "化合燃料 = small red-and-grey fuel canister with yellow hazard stripe (chemfuel)",
            "零部件 = small grey metal mechanical component with gears and bolts (component)",
            "闪耀世界医药 = white-and-blue high-tech medical kit with glowing cyan cross (glitterworld medicine)",
            "中性胺 = small pale blue-white glass vial of neutroamine liquid (neutroamine)",
            "加固炮管 = short dark grey reinforced metal gun barrel (reinforced barrel)",
            // ThingDefs_Items\Items_Resource_RawPlant.xml
            "干草 = stack of dry yellow hay (hay)",
            "精神叶 = bunch of dark green psychoid leaves (psychoid leaves)",
            "龙舌兰果 = pile of bright yellow-orange agave fruit (agave fruit)",
            "莓果 = pile of small red and blue berries (berries)",
            "玉米 = yellow ear of corn with green husk (corn)",
            "菌菇 = bunch of grey-brown raw mushrooms (raw fungus)",
            "啤酒花 = pile of green cone-like hops (hops)",
            "土豆 = pile of brown potatoes (potatoes)",
            "稻米 = pile of white uncooked rice grains (rice)",
            "大麻叶 = bunch of pale green smokeleaf leaves (smokeleaf leaves)",
            // ThingDefs_Items\Items_Resource_Shell.xml
            "反粒子弹头 = large dark grey-and-yellow round antigrain warhead shell (antigrain warhead)",
            "EMP弹 = cylindrical grey shell with glowing blue EMP band (EMP shell)",
            "泡沫灭火弹 = cylindrical white-and-orange firefoam shell (firefoam shell)",
            "高爆弹 = cylindrical dark grey high-explosive shell with yellow band (high-explosive shell)",
            "燃烧弹 = cylindrical grey incendiary shell with orange-red band (incendiary shell)",
            "烟雾弹 = cylindrical grey smoke shell with pale grey band (smoke shell)",
            // ThingDefs_Items\Items_Resource_Stuff.xml
            "魔菇布 = roll of dark purple-red rough devilstrand fabric (devilstrand)",
            "超织物 = roll of glossy white-and-silver high-tech hyperweave fabric (hyperweave)",
            "合成纤维 = roll of blue-grey synthetic synthread fabric (synthread)",
            "原木 = bundle of brown cut wooden logs (wood)",
            "羊驼毛 = soft cream-tan ball of alpaca wool (alpaca wool)",
            "野牛毛 = thick dark brown ball of bison wool (bison wool)",
            "大地懒毛 = shaggy grey-brown ball of megasloth wool (megasloth wool)",
            "雪牛毛 = fluffy pale blue-white ball of muffalo wool (muffalo wool)",
            "羊毛 = fluffy off-white ball of sheep wool (sheep wool)",
            // ThingDefs_Items\Items_Resource_Stuff_Leather.xml
            "熊皮 = folded dark brown bearskin leather sheet (bearskin)",
            "鸟皮 = thin pale tan birdskin leather sheet (birdskin)",
            "蓝色毛皮 = folded blue-grey bluefur pelt sheet (bluefur)",
            "驼皮 = folded sand-tan camelhide leather sheet (camelhide)",
            "栗鼠皮 = very soft pale grey chinchilla fur pelt (chinchilla fur)",
            "狗皮 = folded grey-brown dog leather sheet (dog leather)",
            "象皮 = folded thick wrinkled grey-brown elephant leather (elephant leather)",
            "狐皮 = folded orange-red foxfur pelt (foxfur)",
            "豚鼠皮 = folded small cream-and-brown guinea pig fur pelt (guinea pig fur)",
            "厚重毛皮 = folded thick dark brown heavy fur pelt (heavy fur)",
            "人皮 = folded pale tan human leather sheet (human leather)",
            "轻薄皮革 = folded thin light tan leather sheet (lightleather)",
            "蜥蜴皮 = folded green-brown scaly lizardskin sheet (lizardskin)",
            "豹皮 = folded yellow spotted panthera fur pelt (panthera fur)",
            "杂皮 = patched multicolor leather sheet with stitched pieces (patchleather)",
            "猪皮 = folded pinkish-tan pigskin leather sheet (pigskin)",
            "普通皮革 = folded mid-brown plainleather sheet (plainleather)",
            "犀牛皮 = folded thick grey-brown rhinoceros leather sheet (rhinoceros leather)",
            "敲击兽皮 = folded luxurious cream-white thrumbofur pelt (thrumbofur)",
            "狼皮 = folded grey-and-white wolfskin pelt (wolfskin)",
            // ThingDefs_Misc\Apparel_Belts.xml
            "护盾腰带 = wide tan-brown belt with a glowing blue oval shield emitter buckle (shield belt)",
            // ThingDefs_Misc\Apparel_Headgear.xml
            "斥候头盔 = white-and-grey sleek recon helmet with dark visor (recon helmet)",
            "圆顶礼帽 = white rounded bowler hat with dark band (bowler hat)",
            "防毒口罩 = white folded cloth face mask with ear loops (face mask)",
            "牛仔帽 = brown wide-brimmed cowboy hat (cowboy hat)",
            "兜帽 = white cloth hood with dark opening (hood)",
            "海军头盔 = white-and-grey heavy armored marine helmet with dark faceplate (marine helmet)",
            "心灵防护头盔 = white-and-grey helmet with a silver mesh foil layer over the crown (psychic foil helmet)",
            "简易头盔 = simple grey metal combat helmet with rounded crown (simple helmet)",
            "部落头饰 = tan-and-brown tribal headdress with feathers and bone ornaments (tribal headdress)",
            "御寒帽 = white knitted winter tuque cap with folded brim (tuque)",
            "战争面具 = white-and-dark-grey war mask with fierce painted markings (war mask)",
            "面罩 = white cloth veil covering the lower face (veil)",
            // ThingDefs_Misc\Apparel_Packs.xml
            "消防背包 = white-and-orange firefoam backpack with a small nozzle (firefoam pop pack)",
            "烟罐背包 = white-and-grey backpack with a grey smoke canister (smokepop pack)",
            // ThingDefs_Misc\Apparel_Utility.xml
            "心灵错乱枪 = silver-blue hand-held psychic lance with glowing purple tip (psychic insanity lance)",
            "心灵冲击枪 = silver-blue hand-held psychic lance with glowing cyan tip (psychic shock lance)",
            // ThingDefs_Misc\Apparel_Various.xml
            "斥候装甲 = white-and-grey sleek recon powered armor with dark joints (recon armor)",
            "T恤衫 = white short-sleeved T-shirt with grey collar (T-shirt)",
            "披肩 = white long fabric cape draped over shoulders (cape)",
            "防尘大衣 = tan-brown long duster coat with high collar (duster)",
            "防弹夹克 = white-and-grey padded flak jacket with layered torso (flak jacket)",
            "防弹裤 = white-and-grey padded flak trousers (flak pants)",
            // ThingDefs_Misc\Various_Stone.xml
            "花岗岩砖 = stack of grey speckled granite stone blocks (granite blocks)",
            "石灰岩砖 = stack of pale grey-beige limestone blocks (limestone blocks)",
            "大理石砖 = stack of white marble blocks with grey veining (marble blocks)",
            "砂岩砖 = stack of warm tan-yellow sandstone blocks (sandstone blocks)",
            "板岩砖 = stack of dark blue-grey slate blocks (slate blocks)",
            "花岗岩块 = rough grey speckled granite rock chunk (granite chunk)",
            "石灰岩块 = rough pale grey-beige limestone rock chunk (limestone chunk)",
            "大理石块 = rough white marble rock chunk with grey veins (marble chunk)",
            "砂岩块 = rough tan-yellow sandstone rock chunk (sandstone chunk)",
            "钢渣块 = rough dark grey metallic steel slag chunk (steel slag chunk)",
            "板岩块 = rough dark blue-grey slate rock chunk (slate chunk)",
            "花岗岩 = natural grey speckled granite rock surface (granite)",
            "石灰岩 = natural pale grey-beige limestone rock surface (limestone)",
            "大理石 = natural white marble rock surface with grey veining (marble)",
            "砂岩 = natural warm tan-yellow sandstone rock surface (sandstone)",
            "板岩 = natural dark blue-grey slate rock surface (slate)",
            "光滑的花岗岩 = smooth polished grey speckled granite floor tiles (smoothed granite)",
            "光滑的石灰岩 = smooth polished pale grey-beige limestone floor tiles (smoothed limestone)",
            "光滑的大理石 = smooth polished white marble floor tiles with grey veins (smoothed marble)",
            "光滑的砂岩 = smooth polished tan-yellow sandstone floor tiles (smoothed sandstone)",
            "光滑的板岩 = smooth polished dark blue-grey slate floor tiles (smoothed slate)",
            // ThingDefs_Misc\Weapons\Breach.xml
            "破墙斧 = brown-handled heavy breach axe with a broad dark metal blade (breach axe)",
            // ThingDefs_Misc\Weapons\MeleeMedieval.xml
            "短剑 = short straight silver gladius with brown grip (gladius)",
            "长剑 = long straight silver longsword with crossguard and brown grip (longsword)",
            // ThingDefs_Misc\Weapons\MeleeNeolithic.xml
            "短矛 = short spear with a tan wooden shaft and iron point (ikwa)",
            "匕首 = small curved silver knife with brown handle (knife)",
            // ThingDefs_Misc\Weapons\RangedIndustrial.xml
            "突击步枪 = wooden-and-grey assault rifle with a curved magazine (assault rifle)",
            "自动手枪 = compact black-and-grey automatic pistol (autopistol)",
            "栓动步枪 = long brown wooden-stocked bolt-action rifle (bolt-action rifle)",
            "链式霰弹枪 = compact dark grey automatic chain shotgun with box magazine (chain shotgun)",
            "EMP发射器 = white-and-blue bulky EMP launcher with glowing blue coil (EMP launcher)",
            "重型冲锋枪 = compact wide-caliber grey-and-brown heavy SMG (heavy SMG)",
            "燃烧弹发射器 = wide-barreled brown-and-grey incendiary bolt launcher (incendiary launcher)",
            "冲锋手枪 = small compact grey machine pistol with long magazine (machine pistol)",
            "速射机枪 = bulky multi-barrel grey minigun with rotating barrels and ammo drum (minigun)",
            "泵动霰弹枪 = brown wooden pump shotgun with dark barrel (pump shotgun)",
            "左轮手枪 = compact silver-and-brown revolver (revolver)",
            "烟雾弹发射器 = grey-and-green launcher with a round smoke canister (smoke launcher)",
            // ThingDefs_Misc\Weapons\RangedIndustrialConsumable.xml
            "末日火箭发射器 = large dark grey single-tube doomsday rocket launcher (doomsday rocket launcher)",
            "三重火箭发射器 = bulky grey three-tube triple rocket launcher (triple rocket launcher)",
            // ThingDefs_Misc\Weapons\RangedIndustrialGrenades.xml
            "EMP手榴弹 = small blue-grey cylindrical EMP grenade with glowing blue band (EMP grenades)",
            "破片手榴弹 = small dark green oval fragmentation grenade (frag grenades)",
            // ThingDefs_Misc\Weapons\RangedNeolithic.xml
            "巨弓箭矢 = long brown arrow with pale fletching and broad head (greatbow arrow)",
            "反曲弓箭矢 = long slender arrow with pale fletching (recurve bow arrow)",
            "短弓箭矢 = short light arrow with pale fletching (shortbow arrow)",
            "巨弓 = large dark wood greatbow with heavy limbs and pale string (greatbow)",
            "反曲弓 = curved brown-and-grey recurve bow (recurve bow)",
            "短弓 = short simple brown wooden bow (short bow)",
            "重标枪 = long heavy wooden javelin with dark iron tip (pila)",
            // ThingDefs_Misc\Weapons\RangedSpacer.xml
            "电荷标枪 = sleek white-and-grey charge lance with glowing blue tip (charge lance)",
            "电荷步枪 = white-and-grey futuristic charge rifle with glowing blue barrel (charge rifle)",
            // ThingDefs_Misc\Weapons\RangedSpecial.xml
            "轨道轰炸靶向器 = grey hand-held orbital targeter with red-and-blue screen (orbital bombardment targeter)",
            "轨道能量束靶向器 = white-and-blue hand-held orbital power beam targeter (orbital power beam targeter)",
            "龙卷风靶向器 = grey hand-held tornado generator device with pale blue swirl (tornado generator)",
            // ThingDefs_Misc\Weapons\Weapons_Breach.xml
            "破城炮 = large dark grey thump cannon with a wide short barrel (thump cannon)",
            // ThingDefs_Plants\Plants_Cave.xml
            "萤蕈 = cluster of tall glowing pale blue-green agarilux mushrooms (agarilux)",
            "萤苔 = patch of faintly glowing blue-green bryolux moss (bryolux)",
            "光屎菇 = cluster of pale whitish glowing glowstool mushrooms (glowstool)",
            // ThingDefs_Plants\Plants_Special.xml
            "烧毁的树桩 = charred black-brown burned tree stump (burned stump)",
            "砍断的树桩 = cut brown wooden tree stump with pale top surface (chopped stump)",
            "染料 = small glass jar of vivid magenta-purple dye (dye)",
            "粉碎的树桩 = splintered smashed pale-brown tree stump (smashed stump)",
            // Royalty
            // ThingDefs_Buildings\Buildings_Exotic.xml
            "护盾投射仪 = grey-brown burned-out low-shield emitter device (burnout low-shield)",
            // ThingDefs_Buildings\Buildings_Furniture.xml
            "火盆 = round dark metal brazier with glowing orange coals (brazier)",
            "屏风 = white hanging fabric drape curtain on a dark frame (drape)",
            "宝座 = white-and-grey meditation throne seat with tall ornate back (meditation throne)",
            // ThingDefs_Buildings\Buildings_Mech.xml
            "蚀叶器 = olive-green cylindrical defoliator mechanoid pod with round top (defoliator)",
            "不稳定能量电池 = small cracked blue-grey glowing unstable power cell (unstable power cell)",
            // ThingDefs_Buildings\Buildings_Mech_Activators.xml
            "定时激活器 = small grey round count-down activator timer device (count-down activator)",
            "探测激活器 = small grey-and-green proximity activator sensor pad (proximity activator)",
            // ThingDefs_Buildings\Buildings_Mech_ShieldGenerators.xml
            "机械低角护盾 = grey-and-white low round mechanoid shield generator (mech low-shield)",
            "机械高角护盾 = grey-and-white tall mechanoid shield generator with vertical panels (mech high-shield)",
            // ThingDefs_Buildings\Buildings_Mech_Spawners.xml
            "机械孕育器 = bulky grey-green mechanoid birther pod with mechanical ribs (mech birther)",
            "机械舱 = white-and-grey mechanoid capsule pod with dark hatch (mech capsule)",
            "机械空投信标 = grey-blue mechanoid drop beacon with antenna and blue light (mech drop beacon)",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "法石 = ornate grey-brown animus stone with glowing blue carved runes (animus stone)",
            "冥想点 = dark grey square meditation spot marker (meditation spot)",
            "大型自然圣地 = large pale grey stone shrine with standing pillars and green vines (large nature shrine)",
            "小型自然圣地 = small pale grey stone shrine with a central pillar and vines (small nature shrine)",
            "飞船着陆信标 = grey metal landing beacon with a glowing blue ring (ship landing beacon)",
            // ThingDefs_Buildings\Buildings_MusicalInstruments.xml
            "竖琴 = small brown wooden harp with pale strings (harp)",
            "大键琴 = brown wooden harpsichord with black-and-white keys (harpsichord)",
            "钢琴 = dark brown upright piano with white keys (piano)",
            "未完成的钢琴 = unfinished pale wooden piano frame with exposed parts (unfinished piano)",
            // ThingDefs_Misc\Apparel_Royal.xml
            "紧身胸衣 = white-and-grey laced corset bodice (corset)",
            "淑女帽 = white wide-brimmed ladies hat with a small plume (ladies hat)",
            "褶边礼服衬衫 = white formal shirt with buttons and ruffled collar (formal shirt)",
            // ThingDefs_Misc\Apparel_Various.xml
            "圣装斥候头盔 = white-and-gold sleek prestige recon helmet with gold accents (prestige recon helmet)",
            "圣装海军头盔 = white-and-gold heavy prestige marine helmet with gold faceplate trim (prestige marine helmet)",
            "圣装海军装甲 = white-and-gold heavy prestige marine powered armor (prestige marine armor)",
            "圣装斥候装甲 = white-and-gold sleek prestige recon powered armor (prestige recon armor)",
            "枪械联控器 = small grey-blue gunlink implant device with glowing cyan lens (gunlink)",
            // ThingDefs_Misc\Weapons\MeleeBladelink.xml
            "Δ'单分子剑 = ornate white-silver persona monosword with glowing pale blue edge and complex hilt (persona monosword)",
            "Δ'等离子剑 = ornate grey persona plasmasword with glowing bright orange blade (persona plasmasword)",
            "Δ'宙斯锤 = ornate grey persona warhammer with a glowing cyan-blue capacitor head (persona zeushammer)",
            // ThingDefs_Misc\Weapons\MeleeMedieval.xml
            "战锤 = heavy grey metal warhammer with a square head and brown handle (warhammer)",
            // ThingDefs_Misc\Weapons\OrbitalWeapons.xml
            "机械集群靶向器 = white-and-blue hand-held orbital mech cluster targeter with screen (orbital mech cluster targeter)",
            // Ideology
            // ThingDefs_Buildings\Buildings_Art.xml
            "可怖的雕像 = dark grotesque carved stone sculpture with twisted shapes (terror sculpture)",
            // ThingDefs_Buildings\Buildings_Exotic.xml
            "太空无人机 = small white-and-grey floating space drone with blue lights (spacedrone)",
            // ThingDefs_Buildings\Buildings_Ideo.xml
            "大型祭坛 = large white rectangular stone altar with carved border and central inset (large altar)",
            "中型祭坛 = medium white stone altar with stepped edges (medium altar)",
            "小型祭坛 = small white stone altar block with carved rim (small altar)",
            "塑形舱 = white-and-grey biosculpter pod with a glass canopy and green light (biosculpter pod)",
            "烟壶 = brown wooden hookah-style burnbong pipe with a small bowl (burnbong)",
            "全人宴 = large platter of cooked meat arranged as a feast (cannibal platter)",
            "微光菌炬 = pale glowing blue-green mushroom torch on a wooden stick (fungus darktorch)",
            "木雕 = brown wooden effigy figure with carved limbs (effigy)",
            "符号图像 = dark grey square floor symbol with pale ideogram pattern (ideogram)",
            "香炉 = small brown-and-grey incense shrine bowl with rising smoke (incense shrine)",
            "神经超频装置 = white-and-grey neural supercharger chair with blue glowing headset (neural supercharger)",
            "柴堆 = stack of brown wooden logs and sticks ready to burn (pyre)",
            "仪式举办点 = dark red-brown square ritual spot marker (ritual spot)",
            "献祭旗 = dark red-and-grey hanging sacrificial flag on a pole (sacrificial flag)",
            "速眠装置 = white-and-grey sleep accelerator bed attachment with blue panels (sleep accelerator)",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "散烟器 = grey-green autobong smoke diffuser device with a bowl (autobong)",
            "木鼓 = brown cylindrical wooden drum with a pale skin top (drum)",
            "树精茧 = round green-brown dryad cocoon pod with root-like shell (dryad cocoon)",
            "治愈茧 = green-and-gold dryad healing pod with a glowing center (dryad healing pod)",
            "母树荚种 = small green-brown seed pod from a Gauranlen tree (gaumaker pod)",
            "刑笼 = dark grey iron gibbet cage with a hanging box (gibbet cage)",
            "跪枕 = small white-and-grey kneeling pillow (kneel pillow)",
            "跪垫 = grey rectangular kneeling mat (kneel sheet)",
            "讲台 = brown wooden lectern with slanted top (lectern)",
            "灯球 = glowing pale yellow-white light orb on a small dark stand (lightball)",
            "音响 = grey metal loudspeaker box on a stand (loudspeaker)",
            "长凳 = long brown wooden pew bench (pew)",
            "景盆 = small green bonsai tree in a brown ceramic pot (bonsai pot)",
            "圣物展台 = ornate white-and-gold reliquary display pedestal (reliquary)",
            "枭示 = pale skull mounted on a dark spike (skullspike)",
            "平板床 = grey stone slab bed with a thin mattress (slab bed)",
            "双人平板床 = wide grey stone slab double bed with two pillows (slab double bed)",
            "梳妆台 = white-and-grey vanity styling station with mirror and stool (styling station)",
            // ThingDefs_Buildings\Buildings_Special.xml
            "超凡枢纽核心 = glowing golden-white archonexus core sphere with intricate rings (archonexus core)",
            "超凡结构塔 = tall white-gold archotech tower with glowing geometric panels (archotech tower)",
            "宏伟超凡结构 = large white-gold ornate archotech structure with glowing patterns (grand archotech structure)",
            "超凡主体结构 = white-gold archotech structure block with glowing seams (major archotech structure)",
            // ThingDefs_Misc\Apparel_Headgear.xml
            "威权帽 = white flat-topped authority cap with stiff dark brim (authority cap)",
            "箬帽 = tan conical woven shadecone straw hat (shadecone)",
            "壳帽 = dark grey hard slicecap skull cap (slicecap)",
            // ThingDefs_Misc\Apparel_Various.xml
            "束缚带 = white-and-grey body strap harness wrapped around torso (slave body strap)",
            "布卡罩袍 = large pale blue-white burka covering head and body (burka)",
            // ThingDefs_Plants\Plants_Special.xml
            "砍断的母树树桩 = cut brown Gauranlen tree stump with pale top (chopped gauranlen stump)",
            "母树种子 = small green-brown Gauranlen tree seed (Gauranlen seed)",
            "粉碎的母树树桩 = splintered brown Gauranlen tree stump (smashed gauranlen stump)",
            // Biotech
            // ThingDefs_Buildings\Buildings_Deathrest.xml
            "死眠加速器 = white-and-red deathrest accelerator machine with tubes (deathrest accelerator)",
            "死眠棺材 = white-and-grey deathrest casket with a glass lid and red light (deathrest casket)",
            "糖苷疾行泵 = white-and-grey medical pump device with a green fluid canister (glucosoid pump)",
            "血原增幅器 = white-and-red hemogen amplifier with glowing red vials (hemogen amplifier)",
            "血液提纯泵 = white-and-red hemopump machine with blood bag (hemopump)",
            "心灵增流泵 = white-and-purple psychofluid pump with glowing violet vial (psychofluid pump)",
            // ThingDefs_Buildings\Buildings_Furniture.xml
            "婴儿装饰品 = small pastel-colored hanging baby decoration toy (baby decoration)",
            "婴儿睡眠点 = small dark grey square baby sleeping spot marker (baby sleeping spot)",
            "黑板 = dark green-black blackboard on a brown wooden easel frame (blackboard)",
            "婴儿床 = brown wooden baby crib with pale bedding (crib)",
            "课桌 = small brown wooden school desk with attached chair (school desk)",
            "玩具盒 = brown wooden toy box with colorful blocks (toy box)",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "频带节点 = grey-and-white band node machine with a glowing blue ring (band node)",
            "射频天线 = grey mechband antenna tower with a dish and red light (mechband antenna)",
            "基因装配器 = white-and-blue gene assembler tank with glowing cyan vials (gene assembler)",
            "基因库 = white-and-blue gene bank machine with cylindrical storage tanks (gene bank)",
            "基因提取器 = white-and-grey gene extractor chair with a large circular scanner (gene extractor)",
            "基因处理器 = white-and-grey gene processor unit with glowing blue panels (gene processor)",
            "培育舱 = white-and-grey growth vat cylinder with green liquid window (growth vat)",
            "碟形天线 = large grey mechband dish antenna on a base (mechband dish)",
            "机械超频仪 = white-and-grey mech booster device with glowing green core (mech booster)",
            "清污泵 = white-and-grey pollution pump machine with green tank (pollution pump)",
            "血光火把 = small torch with a red-orange glowing flame (blood torch)",
            "坠毁的机械师飞船 = damaged grey-and-white crashed mechanitor ship wreck (crashed mechanitor ship)",
            "排污发电机 = green-and-grey toxifier generator with glowing green tank (toxifier generator)",
            "简易毒气陷阱 = grey-and-green IED tox trap box with green canister (IED tox trap)",
            "垃圾分解器 = white-and-grey wastepack atomizer machine with green light (wastepack atomizer)",
            // ThingDefs_Buildings\Buildings_Production.xml
            "大型机械培育器 = large grey-and-green mech gestator tank with mechanical arms (large mech gestator)",
            "机械培育器 = grey-and-green mech gestator pod with glass window (mech gestator)",
            "次核编译器 = white-and-grey subcore encoder machine with glowing blue ring (subcore encoder)",
            "裂解扫描仪 = white-and-grey subcore ripscanner with a large circular saw ring (subcore ripscanner)",
            "差分扫描仪 = white-and-blue subcore softscanner bed with scanner frame (subcore softscanner)",
            // ThingDefs_Buildings\Buildings_Rechargers.xml
            "机械充电站 = white-and-green mech recharger platform with glowing green pad (mech recharger)",
            "大型机械充电站 = wide white-and-green large mech recharger platform (large mech recharger)",
            // ThingDefs_Items\Items_Food.xml
            "婴儿食物 = small bowl of pale mushy baby food (baby food)",
            "血原包 = red medical blood pack bag with tube (hemogen pack)",
            // ThingDefs_Items\Items_Resource_Manufactured.xml
            "毒气弹 = cylindrical grey-green tox shell with yellow-green band (tox shell)",
            "次生核心（基础） = dull grey round basic subcore core (basic subcore)",
            "次生核心（高级） = gleaming white-blue round high subcore with glowing ring (high subcore)",
            "次生核心（标准） = grey-and-silver round standard subcore with blue ring (standard subcore)",
            "有毒垃圾 = green-glowing grey toxic wastepack canister (toxic wastepack)",
            // ThingDefs_Items\Items_Resources_RawPlant.xml
            "毒薯 = pile of purple-brown toxipotatoes (toxipotatoes)",
            // ThingDefs_Items\Items_Various.xml
            "超凡胶囊 = small golden-amber glowing archite capsule (archite capsule)",
            "胚胎 = small pinkish human embryo in a clear medical capsule (embryo)",
            "卵细胞 = small pale rounded ovum in a clear protective capsule (ovum)",
            "信号转发器 = small grey-blue mechanoid transponder micro-organ with antenna (mechanoid transponder)",
            "异种胚芽 = small cyan-blue glowing xenogerm biotech canister (xenogerm)",
            // ThingDefs_Misc\Apparel_Child.xml
            "儿童连衫裤 = small pale blue child romper onesie (kid romper)",
            // ThingDefs_Misc\Apparel_Headgear.xml
            "无线耳机 = small grey airwire headset with a glowing blue ear piece (airwire headset)",
            "矩阵耳机 = small grey-and-blue array headset with multiple nodes (array headset)",
            "集成耳机 = small grey integrator headset with cyan light (integrator headset)",
            // ThingDefs_Misc\Apparel_Packs.xml
            "数控背包 = grey-and-white control pack backpack with small screen (control pack)",
            "毒气背包 = grey-and-green tox pack backpack with green canister (tox pack)",
            // ThingDefs_Misc\Apparel_Various.xml
            "重型弹药挎包 = tan-brown heavy bandolier with rows of large bullets (heavy bandolier)",
            "肩带 = white fabric sash sash band (sash)",
            // ThingDefs_Misc\Weapons\RangedIndustrial.xml
            "毒气手榴弹 = small grey-green tox grenade with green band (tox grenades)",
            // ThingDefs_Plants\Plants_Special.xml
            "砍断的粹树桩 = cut pale-grey polux tree stump (chopped polux stump)",
            "粹树种子 = small pale grey-white polux seed (polux seed)",
            "粉碎的粹树桩 = splintered pale-grey polux tree stump (smashed polux stump)",
            // Anomaly
            // ThingDefs_Buildings\Buildings_Misc.xml
            "大气升温器 = large grey-and-orange atmospheric heater tower with vents (atmospheric heater)",
            "延迟苏醒的金属怪形 = hidden dark metallic metalhorror emerging from the ground (delayed metalhorror emerge)",
            "泥土魔方雕塑 = brown dirt cube sculpture (dirt cube sculpture)",
            "电子阻滞器 = grey-blue electric inhibitor device with a glowing blue coil (electric inhibitor)",
            "地绘 = pale carved floor etching pattern on stone (floor etching)",
            "狂热诱发器 = white-and-red frenzy inducer device with glowing red emitter (frenzy inducer)",
            "灰盒 = plain grey cube-shaped gray box (gray box)",
            "战术炮塔机枪 = dark grey tactical turret machine gun on a mount (tactical turret gun)",
            "收容平台 = grey-and-white holding platform with containment markings (holding platform)",
            "收容点 = dark grey square holding spot marker (holding spot)",
            "夜光柱 = tall dark grey-black glowing noctolith pillar with pale light (noctolith)",
            "坑洞 = dark irregular pit burrow hole in the ground (pit burrow)",
            "正在塌陷的地面 = cracked collapsing ground patch with dust (underground emergence)",
            "巨坑 = large dark circular pit gate opening in the ground (pit gate)",
            "潜近探测器 = small grey proximity detector sensor device (proximity detector)",
            "沙子魔方雕塑 = tan sand cube sculpture (sand cube sculpture)",
            "废料魔方雕塑 = multicolor scrap cube sculpture (scrap cube sculpture)",
            "安全大门 = heavy grey metal security door with reinforced panels (security door)",
            "碎片阻滞器 = white-and-blue shard inhibitor device with glowing shards (shard inhibitor)",
            "睡眠抑制器 = white-and-grey sleep suppressor machine with a dark dome (sleep suppressor)",
            "石制魔方雕塑 = grey stone cube sculpture (stone cube sculpture)",
            "简易死灵陷阱 = grey-and-purple IED deadlife trap box with dark canister (IED deadlife trap)",
            "战术炮塔 = dark grey tactical turret on an armored base (tactical turret)",
            // ThingDefs_Buildings\Buildings_Power.xml
            "汲电器 = grey-and-blue electroharvester machine with lightning coils (electroharvester)",
            // ThingDefs_Buildings\Buildings_Production.xml
            "活铁采集器 = large grey-and-red bioferrite harvester with glowing red core (bioferrite harvester)",
            "活铁塑造台 = grey-and-red bioferrite shaper workbench with tools (bioferrite shaper)",
            "血清实验台 = white-and-grey serum lab bench with vials and equipment (serum lab)",
            // ThingDefs_Items\Items_Resource_Manufactured.xml
            "思滞血清 = small grey medical injector vial with pale liquid (mind-numb serum)",
            "死灵弹 = cylindrical dark grey deadlife shell with purple band (deadlife shell)",
            // ThingDefs_Items\Items_Resource_Stuff.xml
            "活铁 = jagged dark red iron crystalline metal chunk with faint glow (bioferrite)",
            "灰质 = lumpy grey biological gray matter mass (gray)",
            "骇人皮革 = folded dark black-red dread leather sheet (dread leather)",
            // ThingDefs_Items\Items_Various.xml
            "神经组织块 = lumpy pink-grey fleshmass neural lump (fleshmass neural lump)",
            "金色魔方 = shining golden cube artifact (golden cube)",
            "灰色血肉样本 = grey fleshy mass sample in a container (gray flesh sample)",
            "扭曲肉 = lumpy pale pink twisted meat chunk (twisted meat)",
            "巨石碎块 = dark grey angular monolith fragment shard (monolith fragment)",
            "幽魂肉块 = lumpy pale pink-white revenant flesh chunk (revenant flesh chunk)",
            "幽魂脊椎 = curved pale grey-white revenant spine bone (revenant spine)",
            "暗黑超凡碎片 = dark purple-black glowing shard fragment (shard)",
            // ThingDefs_Misc\Apparel_Packs.xml
            "眩光照明弹 = small grey-and-orange disruptor flare canister (disruptor flare)",
            "炮塔背包胶囊 = small grey cylindrical turret pack capsule (turret pack capsule)",
            // ThingDefs_Misc\Apparel_Utility.xml
            "生物突变枪 = silver-grey biomutation lance with glowing green tip (biomutation lance)",
            "碎片错乱枪 = silver-purple shard insanity lance with glowing violet tip (shard insanity lance)",
            "碎片冲击枪 = silver-blue shard shock lance with glowing cyan tip (shard shock lance)",
            // ThingDefs_Misc\Weapons\Weapons_RangedHoraxian.xml
            "麻痹毒弩 = compact crossbow-like nerve spiker with green-tipped spikes (nerve spiker)",
            "麻痹毒刺 = small dark green nerve spike bolt (nerve spike)",
            // ThingDefs_Plants\Plants_Special.xml
            "砍断的厄兆噬树桩 = cut dark brown harbinger tree stump with pale top (chopped harbinger stump)",
            "厄兆噬树种子 = small dark brown-green harbinger seed pod (harbinger seed)",
            "粉碎的厄兆噬树桩 = splintered dark brown harbinger tree stump (smashed harbinger stump)",
            // Odyssey
            // ThingDefs_Buildings\Buildings_Art.xml
            "雕像 = pale stone carved humanoid statue on a pedestal (statue)",
            // ThingDefs_Buildings\Buildings_Furniture.xml
            "儿童服装架 = small white-and-grey kid outfit stand rack with tiny clothes (kid outfit stand)",
            "服装架 = white-and-grey outfit stand rack with hanging clothes (outfit stand)",
            // ThingDefs_Buildings\Buildings_Gravship.xml
            "小型化合燃料箱 = small red-and-grey cylindrical chemfuel tank (small chemfuel tank)",
            "燃料优化器 = white-and-grey fuel optimizer engine attachment with pipes (fuel optimizer)",
            "逆重锚 = grey-and-blue grav anchor machine with a glowing blue core (grav anchor)",
            "逆重引擎 = large grey-and-blue grav engine cylinder with glowing cyan rings (grav engine)",
            "逆重力场延展器 = grey-and-blue grav field extender module with cyan panels (grav field extender)",
            "逆重飞船舱壁 = grey-blue gravship hull wall panel with metallic plating (gravship hull)",
            "大型化合燃料箱 = large red-and-grey cylindrical chemfuel tank (large chemfuel tank)",
            "大型推进器 = large grey-and-blue thruster nozzle with copper coils (large thruster)",
            "飞船控制台 = white-and-blue pilot console desk with screens and controls (pilot console)",
            "机械族飞船残骸 = damaged dark grey mechanoid ship chunk wreck (mechanoid ship chunk)",
            "信号干扰器 = grey signal jammer dish device with red light (signal jammer)",
            "小型推进器 = small grey-and-blue thruster nozzle (small thruster)",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "远古防爆门 = heavy dark grey ancient blast door with rugged plates (ancient blast door)",
            "远古炸药箱 = dark grey ancient explosives crate with yellow hazard marks (ancient explosives crate)",
            "加固墙 = thick dark grey fortified wall block with reinforced plating (fortified wall)",
            "远古逆重引擎 = large worn grey ancient grav engine cylinder (ancient grav engine)",
            "远古逆重反应堆 = worn grey-and-cyan ancient grav reactor cylinder (ancient grav reactor)",
            "远古仓库入口 = dark stone ancient stockpile entrance archway (ancient stockpile entrance)",
            "远古仓库出口 = dark stone ancient stockpile exit archway (ancient stockpile exit)",
            "远古采矿炸药 = dark grey ancient mining charge explosive pack (ancient mining charge)",
            "远古安保终端 = grey ancient security terminal console on a pedestal (ancient security terminal)",
            "远古环境改造装置 = large grey-green ancient terraformer machine with glowing core (ancient terraformer)",
            "远古运输舱 = worn white-grey ancient transport pod with dark hatch (ancient transport pod)",
            "远古上行链路 = grey ancient uplink antenna tower with dish (ancient uplink)",
            "反舰射线炮 = large grey-blue anticraft beam cannon with long barrel (anticraft beam)",
            "主脑核心 = large glowing pink-white fleshy cerebrex core with machine parts (cerebrex core)",
            "被毁的主脑核心 = shattered dark grey-pink destroyed cerebrex core wreck (destroyed cerebrex core)",
            "主脑稳定器 = white-and-pink cerebrex stabilizer machine with tubes (cerebrex stabilizer)",
            "蝗虫茧 = round tan-brown locust cocoon pod (locust cocoon)",
            "卵囊 = cluster of pale cream egg sacs (egg sac)",
            "高斯炮 = large grey-blue gauss cannon turret with long barrel (gauss cannon)",
            "机械运输舱 = white-and-grey mechanoid drop pod with dark hatch (mechanoid drop pod)",
            "机械处理器 = grey mechanoid processor machine core with circuits (mechanoid processor)",
            "机械主巢孕育器 = grey-green mechhive birther pod with organic ribs (mechhive birther)",
            "机械阵列桩 = grey mech pylon tower with glowing blue nodes (mech pylon)",
            "机械族中继器 = white-and-grey mechanoid relay tower with blue light (mechanoid relay)",
            "坠毁的机械族中继器 = damaged grey crashed mechanoid relay tower wreck (crashed mechanoid relay)",
            "中继稳定器 = white-and-blue relay stabilizer device with antenna (relay stabilizer)",
            "载客穿梭机 = white-and-grey passenger shuttle with dark windows (passenger shuttle)",
            "勘测扫描仪 = grey-blue surveying scanner dish on a tripod (surveying scanner)",
            // ThingDefs_Buildings\Buildings_Orbital.xml
            "轨道扫描仪 = large grey-blue orbital scanner dish on a base (orbital scanner)",
            "氧气泵 = white-and-blue oxygen pump machine with tanks (oxygen pump)",
            "真空屏障 = white-and-blue vac barrier emitter with glowing cyan field (vac barrier)",
            // ThingDefs_Buildings\Buildings_Security.xml
            "猎手陷阱 = grey-and-brown hunter trap mechanism with spikes (hunter trap)",
            "胡蜂陷阱 = grey-and-yellow wasp trap device with bait (wasp trap)",
            // ThingDefs_Buildings\Buildings_Security_Turrets.xml
            "远古守卫炮塔机枪 = dark grey ancient defender turret gun on a mount (ancient defender turret gun)",
            "远古守卫炮塔 = dark grey ancient defender turret base with glowing red sensor (ancient defender turret)",
            // ThingDefs_Items\Items_Exotic.xml
            "阿尔法敲击兽角 = long curved pale-cream alpha thrumbo horn with gold-brown base (alpha thrumbo horn)",
            "乳齿象牙 = long curved yellowed-ivory mastodon tusk (mastodon tusk)",
            "感知催化剂 = small cyan-blue glowing sentience catalyst injector vial (sentience catalyst)",
            // ThingDefs_Items\Items_Resource_AnimalProduct.xml
            "短吻鳄蛋（已受精） = medium pale white alligator egg (alligator egg, fertilized)",
            "短吻鳄蛋（未受精） = medium pale white alligator egg (alligator egg, unfertilized)",
            "蓝鸲蛋（已受精） = small pale blue bluebird egg (bluebird egg, fertilized)",
            "蓝鸲蛋（未受精） = small pale blue bluebird egg (bluebird egg, unfertilized)",
            "乌鸦蛋（已受精） = small dark blue-green crow egg (crow egg, fertilized)",
            "乌鸦蛋（未受精） = small dark blue-green crow egg (crow egg, unfertilized)",
            "火烈鸟蛋（已受精） = medium pale pink-white flamingo egg (flamingo egg, fertilized)",
            "火烈鸟蛋（未受精） = medium pale pink-white flamingo egg (flamingo egg, unfertilized)",
            "苍鹭蛋（已受精） = medium pale blue-grey heron egg (heron egg, fertilized)",
            "苍鹭蛋（未受精） = medium pale blue-grey heron egg (heron egg, unfertilized)",
            "金刚鹦鹉蛋（已受精） = medium white macaw egg (macaw egg, fertilized)",
            "金刚鹦鹉蛋（未受精） = medium white macaw egg (macaw egg, unfertilized)",
            "巨蜥蛋（已受精） = medium pale cream monitor lizard egg (monitor lizard egg, fertilized)",
            "巨蜥蛋（未受精） = medium pale cream monitor lizard egg (monitor lizard egg, unfertilized)",
            "孔雀蛋（已受精） = medium pale cream peafowl egg (peafowl egg, fertilized)",
            "孔雀蛋（未受精） = medium pale cream peafowl egg (peafowl egg, unfertilized)",
            "企鹅蛋（已受精） = medium white penguin egg (penguin egg, fertilized)",
            "企鹅蛋（未受精） = medium white penguin egg (penguin egg, unfertilized)",
            "鹌鹑蛋（已受精） = small speckled brown quail egg (quail egg, fertilized)",
            "鹌鹑蛋（未受精） = small speckled brown quail egg (quail egg, unfertilized)",
            "海龟蛋（已受精） = small round white sea turtle egg (sea turtle egg, fertilized)",
            "海龟蛋（未受精） = small round white sea turtle egg (sea turtle egg, unfertilized)",
            "麻雀蛋（已受精） = very small pale speckled sparrow egg (sparrow egg, fertilized)",
            "麻雀蛋（未受精） = very small pale speckled sparrow egg (sparrow egg, unfertilized)",
            "天鹅蛋（已受精） = large pale grey-white swan egg (swan egg, fertilized)",
            "天鹅蛋（未受精） = large pale grey-white swan egg (swan egg, unfertilized)",
            "秃鹫蛋（已受精） = medium pale cream vulture egg (vulture egg, fertilized)",
            "秃鹫蛋（未受精） = medium pale cream vulture egg (vulture egg, unfertilized)",
            "乳齿象毛 = thick shaggy dark brown ball of mastodon wool (mastodon wool)",
            "麝牛毛 = thick dark brown-grey ball of muskox wool (muskox wool)",
            // ThingDefs_Items\Items_Resource_Fish.xml
            "鲈鱼 = greenish-brown freshwater bass fish (bass)",
            "青鱼 = slender blue-silver bluefish (bluefish)",
            "鲶鱼 = grey-brown whiskered catfish (catfish)",
            "鳕鱼 = pale speckled grey-brown cod fish (cod)",
            "角鲨 = small grey shark-like dogfish fish (dogfish)",
            "比目鱼 = flat brown speckled flounder fish (flounder)",
            "霜鱼 = pale icy blue-white elongated frostfish (frostfish)",
            "孔雀鱼 = tiny colorful blue-and-orange guppy fish (guppy)",
            "马林鱼 = large blue-silver marlin with long bill (marlin)",
            "食人鱼 = small sharp-toothed red-bellied piranha fish (piranha)",
            "三文鱼 = orange-pink salmon fish with pale belly (salmon)",
            "罗非鱼 = silver-grey tilapia fish (tilapia)",
            "毒鱼 = sickly green-purple glowing toxfish (toxfish)",
            "金枪鱼 = large sleek blue-silver tuna fish (tuna)",
            // ThingDefs_Items\Items_Resource_Misc.xml
            "逆重板 = flat blue-grey gravlite metal panel with faint cyan sheen (gravlite panel)",
            "穿梭机引擎 = grey-blue shuttle engine thruster with nozzle (shuttle engine)",
            // ThingDefs_Items\Items_Resource_Stuff.xml
            "黑曜石 = glossy black volcanic obsidian shard (obsidian)",
            // ThingDefs_Items\Items_Resource_Stuff_Leather.xml
            "阿尔法敲击兽皮 = folded luxurious pale cream-gold thrumbomane pelt (thrumbomane)",
            "犰狳皮 = folded tan-brown armored armadillo leather sheet (armadillo leather)",
            "河马皮 = folded thick grey-brown hippo leather sheet (hippo leather)",
            "乳齿象皮 = folded thick dark brown mastodon leather sheet (mastodon leather)",
            "水貂皮 = folded soft dark brown mink fur pelt (mink fur)",
            "海豹皮 = folded smooth grey sealskin pelt (sealskin)",
            // ThingDefs_Misc\Apparel_Packs.xml
            "主脑节点 = glowing pink-and-grey cerebrex node device with tendrils (cerebrex node)",
            "猎手背包胶囊 = small grey cylindrical hunter pack capsule (hunter pack capsule)",
            // ThingDefs_Misc\Weapons\Ranged_Spacer.xml
            "脉冲射线炮 = long grey-and-blue beam repeater energy cannon (beam repeater)",
            // ThingDefs_Plants\Plants_Special.xml
            "源壤古树种子 = small pale gold-green archean tree seed (archean seed)",
            "砍断的源壤古树桩 = cut pale yellow-brown archean tree stump (chopped archean stump)",
            "粉碎的源壤古树桩 = splintered pale yellow-brown archean tree stump (smashed archean stump)"
        };

        private const string BuiltInVersionMark = "# 内置词条版本: 3";

        private const string FileHeader = "# RimAiVinci 提示词词典\n" +
            "# 每行一条：原词 = 英文视觉画面描述，# 开头为注释。\n" +
            "# 词典会在提示词删除非 ASCII 字符之前替换中文物品、服装、武器与背景词。\n" +
            BuiltInVersionMark + "\n";

        private static string BuiltInContent
        {
            get { return FileHeader + string.Join("\r\n", BuiltInLines) + "\r\n"; }
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            lock (syncLock)
            {
                if (loaded) return;
                try
                {
                    if (!File.Exists(StorePath))
                    {
                        WriteFile(BuiltInContent);
                        entries = ParseLines(BuiltInLines);
                    }
                    else
                    {
                        string[] lines = File.ReadAllLines(StorePath, Encoding.UTF8);
                        List<KeyValuePair<string, string>> parsed = ParseLines(lines);
                        bool hasContentLines = lines.Any(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith("#"));
                        bool hasVersionMark = lines.Any(l => string.Equals(l.Trim(), BuiltInVersionMark, StringComparison.Ordinal));
                        if (!hasVersionMark && hasContentLines)
                        {
                            Dictionary<string, int> indexByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                            for (int i = 0; i < parsed.Count; i++)
                            {
                                indexByKey[parsed[i].Key] = i;
                            }
                            foreach (KeyValuePair<string, string> kv in ParseLines(BuiltInLines))
                            {
                                int at;
                                if (indexByKey.TryGetValue(kv.Key, out at))
                                {
                                    parsed[at] = kv;
                                }
                                else
                                {
                                    indexByKey[kv.Key] = parsed.Count;
                                    parsed.Add(kv);
                                }
                            }
                            entries = parsed;
                            try
                            {
                                WriteFile(BuildFileContent(entries));
                            }
                            catch (Exception ex)
                            {
                                Log.Warning("[RimAiVinci] 提示词词典升级写入失败: " + ex.Message);
                            }
                        }
                        else if (parsed.Count == 0 && hasContentLines)
                        {
                            Log.Warning("[RimAiVinci] 提示词词典文件没有有效条目，已回退内置词表: " + StorePath);
                            entries = ParseLines(BuiltInLines);
                        }
                        else
                        {
                            entries = parsed;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] 提示词词典加载失败，已回退内置词表: " + ex.Message);
                    entries = ParseLines(BuiltInLines);
                }
                loaded = true;
            }
        }

        private static List<KeyValuePair<string, string>> ParseLines(IEnumerable<string> lines)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<string> order = new List<string>();
            if (lines != null)
            {
                foreach (string raw in lines)
                {
                    if (raw == null) continue;
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || eq >= line.Length - 1) continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (key.Length == 0 || value.Length == 0) continue;
                    if (!map.ContainsKey(key)) order.Add(key);
                    map[key] = value;
                }
            }
            List<KeyValuePair<string, string>> result = new List<KeyValuePair<string, string>>();
            foreach (string key in order)
            {
                result.Add(new KeyValuePair<string, string>(key, map[key]));
            }
            return result;
        }

        private static void WriteFile(string content)
        {
            string dir = Path.GetDirectoryName(StorePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(StorePath, content, new UTF8Encoding(false));
        }

        private static string BuildFileContent(List<KeyValuePair<string, string>> list)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(FileHeader);
            foreach (var kv in list)
            {
                sb.Append(kv.Key).Append(" = ").Append(kv.Value).Append("\r\n");
            }
            return sb.ToString();
        }

        public static List<KeyValuePair<string, string>> GetEntries()
        {
            EnsureLoaded();
            lock (syncLock)
            {
                return entries.ToList();
            }
        }

        public static List<KeyValuePair<string, string>> GetDefaultEntries()
        {
            return ParseLines(BuiltInLines);
        }

        public static void SaveAll(IEnumerable<KeyValuePair<string, string>> newEntries)
        {
            EnsureLoaded();
            List<KeyValuePair<string, string>> cleaned = new List<KeyValuePair<string, string>>();
            if (newEntries != null)
            {
                foreach (var kv in newEntries)
                {
                    string key = (kv.Key ?? "").Trim();
                    string value = (kv.Value ?? "").Trim();
                    if (key.Length == 0 || value.Length == 0) continue;
                    int existing = cleaned.FindIndex(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));
                    if (existing >= 0) cleaned[existing] = new KeyValuePair<string, string>(key, value);
                    else cleaned.Add(new KeyValuePair<string, string>(key, value));
                }
            }
            lock (syncLock)
            {
                entries = cleaned;
                try
                {
                    WriteFile(BuildFileContent(entries));
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] 提示词词典保存失败: " + ex.Message);
                }
            }
        }

        public static void RestoreDefaults()
        {
            EnsureLoaded();
            lock (syncLock)
            {
                entries = ParseLines(BuiltInLines);
                try
                {
                    WriteFile(BuiltInContent);
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] 提示词词典恢复默认失败: " + ex.Message);
                }
            }
        }

        public class ModDictionaryCandidate
        {
            public string Key;
            public string Value;
            public string SourceMod;
            public string DefName;
            public bool AlreadyExists;
        }

        /// <summary>扫描已加载的非官方模组 ThingDef，返回中文名与英文草稿，不修改词典文件。</summary>
        public static List<ModDictionaryCandidate> ScanLoadedModItems()
        {
            EnsureLoaded();
            HashSet<string> existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            lock (syncLock)
            {
                foreach (KeyValuePair<string, string> kv in entries) existingKeys.Add(kv.Key);
            }
            foreach (KeyValuePair<string, string> kv in ParseLines(BuiltInLines)) existingKeys.Add(kv.Key);

            Dictionary<string, Dictionary<string, string>> englishByRoot =
                new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<ModDictionaryCandidate> result = new List<ModDictionaryCandidate>();

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def == null) continue;
                ModContentPack mod = def.modContentPack;
                if (mod == null || mod.IsCoreMod || mod.IsOfficialMod) continue;
                string key = (def.label ?? "").Trim();
                if (key.Length < 2 || key.IndexOf('=') >= 0 || key.IndexOf('\n') >= 0 || key.IndexOf('\r') >= 0) continue;
                if (!HasChinese(key)) continue;
                if (!seenKeys.Add(key)) continue;

                string root = mod.RootDir ?? "";
                Dictionary<string, string> englishMap;
                if (!englishByRoot.TryGetValue(root, out englishMap))
                {
                    englishMap = LoadModEnglishLabels(root);
                    englishByRoot[root] = englishMap;
                }
                string draft;
                if (!englishMap.TryGetValue(def.defName, out draft) || string.IsNullOrWhiteSpace(draft))
                {
                    draft = HumanizeDefName(def.defName);
                }
                draft = (draft ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                if (draft.Length == 0) continue;

                string source = !string.IsNullOrEmpty(mod.Name) ? mod.Name
                    : (!string.IsNullOrEmpty(mod.PackageId) ? mod.PackageId : root);
                result.Add(new ModDictionaryCandidate
                {
                    Key = key,
                    Value = draft,
                    SourceMod = source ?? "",
                    DefName = def.defName ?? "",
                    AlreadyExists = existingKeys.Contains(key)
                });
            }

            result.Sort((a, b) =>
            {
                int byMod = string.Compare(a.SourceMod, b.SourceMod, StringComparison.CurrentCultureIgnoreCase);
                if (byMod != 0) return byMod;
                return string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase);
            });
            return result;
        }

        private static bool HasChinese(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '\u4e00' && c <= '\u9fff') return true;
            }
            return false;
        }

        private static string HumanizeDefName(string defName)
        {
            string name = (defName ?? "").Trim();
            if (name.Length == 0) return "";
            int us = name.LastIndexOf('_');
            if (us >= 0 && us < name.Length - 1) name = name.Substring(us + 1);

            StringBuilder sb = new StringBuilder(name.Length + 8);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '_' || c == '-') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c))
                {
                    char prev = name[i - 1];
                    char next = i + 1 < name.Length ? name[i + 1] : '\0';
                    if (char.IsLower(prev) || char.IsDigit(prev) || (char.IsUpper(prev) && char.IsLower(next)))
                        sb.Append(' ');
                }
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Trim();
        }

        private static Dictionary<string, string> LoadModEnglishLabels(string rootDir)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (string.IsNullOrEmpty(rootDir)) return map;
                string langRoot = Path.Combine(rootDir, "Languages");
                if (!Directory.Exists(langRoot)) return map;
                foreach (string langDir in Directory.GetDirectories(langRoot))
                {
                    string langName = Path.GetFileName(langDir);
                    if (!langName.StartsWith("English", StringComparison.OrdinalIgnoreCase)) continue;
                    string defDir = Path.Combine(Path.Combine(Path.Combine(langDir, "DefInjected"), "ThingDef"));
                    if (!Directory.Exists(defDir)) continue;
                    foreach (string file in Directory.GetFiles(defDir, "*.xml", SearchOption.AllDirectories))
                    {
                        try
                        {
                            XDocument doc = XDocument.Load(file);
                            foreach (XElement el in doc.Descendants())
                            {
                                string local = el.Name.LocalName;
                                const string suffix = ".label";
                                if (!local.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
                                string defName = local.Substring(0, local.Length - suffix.Length);
                                if (defName.Length == 0) continue;
                                string value = (el.Value ?? "").Trim();
                                if (value.Length > 0) map[defName] = value;
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
            return map;
        }

        /// <summary>单次扫描替换，最长词优先，替换结果不会被再次匹配（防级联替换）。</summary>
        public static string Apply(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            EnsureLoaded();
            List<KeyValuePair<string, string>> snapshot;
            lock (syncLock)
            {
                snapshot = entries.ToList();
            }
            if (snapshot.Count == 0) return text;
            snapshot = snapshot.OrderByDescending(kv => kv.Key.Length).ToList();

            StringBuilder sb = new StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                bool matched = false;
                for (int k = 0; k < snapshot.Count; k++)
                {
                    string key = snapshot[k].Key;
                    if (key.Length == 0 || i + key.Length > text.Length) continue;
                    if (string.Compare(text, i, key, 0, key.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        sb.Append(snapshot[k].Value);
                        i += key.Length;
                        matched = true;
                        break;
                    }
                }
                if (!matched)
                {
                    sb.Append(text[i]);
                    i++;
                }
            }
            return sb.ToString();
        }
    }
}
