using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Verse;

namespace RimAiVinci
{
    /// <summary>
    /// 提示词词典存储：把游戏内中文标签替换成简短的英文画面词。
    /// 保存在 RimAiVinci 用户数据目录的 PromptDictionary.txt，跨存档共享，工坊更新不会覆盖。
    /// 格式：原词 = 英文短画面词，# 开头为注释。匹配最长词优先，单次扫描不级联替换。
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
            "草药 = healing herbs",
            "医药 = medicine",
            "餐盘 = simple meal on a tray",
            "奢侈餐 = fine meal",
            "包装生存食品 = packaged survival meal",
            "啤酒 = bottle of beer",
            "巧克力 = chocolate bar",
            "木床 = wooden bed",
            "研究台 = research bench",
            "工作台 = crafting workbench",
            "灶台 = stove",
            "屠宰台 = butcher table",
            "裁缝台 = tailoring bench",
            "锻造台 = smithy",
            "机械加工台 = machining table",
            "蓄电池 = battery",
            "太阳能板 = solar panel",
            "风力发电机 = wind turbine",
            "地热发电机 = geothermal generator",
            "篝火 = campfire",
            "火把 = torch",
            "餐桌 = dining table",
            "椅子 = chair",
            "储物架 = shelf",
            "玻璃钢 = plasteel",
            "钢铁 = steel",
            "黄金 = gold",
            "白银 = silver",
            "零件 = mechanical component",
            "高级零部件 = advanced component",
            "翡翠 = jade",
            "铀 = uranium",
            "布 = cloth",
            "皮革 = leather",
            "机械体 = mechanoid machine",
            "护甲 = armor",
            "头盔 = helmet",
            "大衣 = long coat",
            "夹克 = jacket",
            "衬衫 = shirt",
            "裤子 = pants",
            "靴子 = boots",
            "帽子 = hat",
            "背包 = backpack",
            "防弹背心 = flak vest",
            "防弹头盔 = flak helmet",
            "风雪大衣 = parka",
            "部落装 = tribalwear",
            "连衣裙 = dress",
            "长袍 = robe",
            "板甲 = plate armor",
            "动力装甲 = power armor",
            "海军装甲 = marine armor",
            "毛皮大衣 = heavy fur coat",
            "皮革大衣 = leather duster",
            "步枪 = assault rifle",
            "手枪 = revolver",
            "霰弹枪 = shotgun",
            "狙击步枪 = sniper rifle",
            "冲锋枪 = submachine gun",
            "轻机枪 = light machine gun",
            "重机枪 = heavy machine gun",
            "榴弹发射器 = grenade launcher",
            "火箭筒 = rocket launcher",
            "手榴弹 = frag grenade",
            "燃烧瓶 = molotov cocktail",
            "剑 = sword",
            "刀 = knife",
            "弓 = bow",
            "盾牌 = shield",
            "长矛 = spear",
            "钉头锤 = mace",
            "棍棒 = club",
            "战斧 = battle axe",
            "大剑 = greatsword",
            // Royalty 皇权
            "便携护盾背包 = portable shield pack",
            "跳跃背包 = jump pack",
            "灵质头套 = psyfocus skullcap",
            "灵质头盔 = psyfocus helmet",
            "灵质长袍 = psyfocus robe",
            "灵质衬衫 = psyfocus shirt",
            "灵质马甲 = psyfocus vest",
            "贝雷帽 = beret",
            "冠冕 = coronet",
            "皇冠 = royal crown",
            "星尘皇冠 = stellic crown",
            "高顶礼帽 = top hat",
            "皇家长袍 = royal robe",
            "贵族马甲 = noble vest",
            "骑士装甲 = cataphract armor",
            "凤凰装甲 = phoenix armor",
            "圣装骑士装甲 = prestige cataphract armor",
            "骑士头盔 = cataphract helmet",
            "圣装骑士头盔 = prestige cataphract helmet",
            "飞蝗装甲 = locust armor",
            "掷弹装甲 = grenadier armor",
            "单分子剑 = monosword",
            "等离子剑 = plasma sword",
            "宙斯锤 = zeushammer",
            "灵质权杖 = psyfocus staff",
            "微光火盆 = glower brazier",
            "宏伟宝座 = grand throne",
            "护盾核心 = shield core",
            "仙树 = animus tree",
            "灵草 = spirit herb",
            // Ideology 文化
            "头巾 = headwrap",
            "奴隶项圈 = slave collar",
            "睡帽 = nightcap",
            "裹头巾 = turban",
            "毛皮帽 = fur hat",
            "假面 = face mask",
            "眼罩 = eyepatch",
            "荆棘皇冠 = thorn crown",
            "宏伟祭坛 = grand altar",
            "微光火把 = glower torch",
            "圣诞树 = christmas tree",
            "母树 = gauranlen tree",
            // Biotech 生物科技
            "儿童头盔 = child helmet",
            "儿童风雪大衣 = child parka",
            "儿童衬衫 = child shirt",
            "儿童裤子 = child pants",
            "儿童部落装 = child tribalwear",
            "防毒面具 = gas mask",
            "机械领主头盔 = mechlord helmet",
            "机械领主装甲 = mechlord armor",
            "重型护盾装置 = heavy shield pack",
            "带宽背包 = bandwidth pack",
            "机械指挥官头盔 = mechcommander helmet",
            "火焰弓 = flame bow",
            "毒气弹发射器 = tox grenade launcher",
            "迷你霰弹枪 = mini shotgun",
            "死眠扩容血清 = deathrest capacity serum",
            "纳米结构芯片 = nanostructuring chip",
            "能量汇聚芯片 = powerfocus chip",
            "同步信号芯片 = signal chip",
            "次生核心 = subcore",
            "基因组 = xenogene",
            // Anomaly 异象
            "仪式兜帽 = ritual hood",
            "仪式面具 = ritual mask",
            "死灵背包 = necro pack",
            "眩光背包 = glowpack",
            "炮塔背包 = turret pack",
            "实验服 = lab coat",
            "强力血清 = strength serum",
            "钢血血清 = steelblood serum",
            "虚空视界血清 = void vision serum",
            "食尸鬼复活血清 = ghoul resurrection serum",
            "死灵胶囊 = deadlife capsule",
            "活铁发电机 = bioferrite generator",
            "虚空巨石 = void monolith",
            // Odyssey 奥德赛
            "真空头盔 = vacuum helmet",
            "真空服 = vacuum suit",
            "儿童真空服 = child vacuum suit",
            "猎手背包 = hunter pack",
            "地狱猫步枪 = hellcat rifle",
            "焚烬者喷射器 = incinerator",
            "逆重核心 = gravcore",
            "逆重核心能量电池 = gravcore battery",
            "逆重飞船护盾发生器 = gravship shield generator",
            "助驾核心 = pilot core",
            "源壤古树 = ancient earth tree",
            "特化突击步枪 = specialized assault rifle",
            "特化巨弓 = specialized greatbow",
            // 原版与DLC官方词条（中文名取官方简中标签，英文取游戏内英文标签）
            // Core
            // ThingDefs_Buildings\Buildings_Art.xml
            "宏伟雕塑 = grand sculpture",
            "大雕塑 = large sculpture",
            "小雕塑 = small sculpture",
            "雪人 = snowman",
            // ThingDefs_Buildings\Buildings_Exotic.xml
            "飞船部件（枯萎） = ship part (defoliator)",
            "飞船部件（灵质） = ship part (psychic droner)",
            "飞船残骸 = ship chunk",
            "帝国穿梭机 = imperial shuttle",
            "坠毁的帝国穿梭机 = crashed shuttle",
            // ThingDefs_Buildings\Buildings_Furniture.xml
            "动物床铺 = animal bed",
            "动物睡眠箱 = animal sleeping box",
            "动物睡眠点 = animal sleeping spot",
            "扶手椅 = armchair",
            "单人床 = bed",
            "睡袋 = bedroll",
            "双人睡袋 = double bedroll",
            "书柜 = bookcase",
            "小书柜 = small bookcase",
            "沙发 = couch",
            "餐椅 = dining chair",
            "双人床 = double bed",
            "双人睡眠点 = double sleeping spot",
            "矮柜 = dresser",
            "床头柜 = end table",
            "泛光灯 = flood light",
            "医疗床 = hospital bed",
            "花盆 = plant pot",
            "豪华双人床 = royal bed",
            "物品架 = shelf",
            "小物品架 = small shelf",
            "睡眠点 = sleeping spot",
            "落地灯 = standing lamp",
            "凳子 = stool",
            "太阳灯 = sun lamp",
            "桌子（1x2） = table (1x2)",
            "桌子（2x2） = table (2x2)",
            "桌子（2x4） = table (2x4)",
            "桌子（3x3） = table (3x3)",
            "壁挂火把 = wall torch lamp",
            "壁灯 = wall lamp",
            // ThingDefs_Buildings\Buildings_Joy.xml
            "台球桌 = billiards table",
            "象棋桌 = chess table",
            "平板电视 = flatscreen television",
            "皇家博弈棋 = Game-of-Ur board",
            "投石圈 = hoopstone ring",
            "马蹄钉 = horseshoes pin",
            "巨屏电视 = megascreen television",
            "扑克桌 = poker table",
            "望远镜 = telescope",
            "显像管电视 = tube television",
            // ThingDefs_Buildings\Buildings_Mech.xml
            "燃烧的能量电池 = burning power cell",
            "机械节点 = mech node",
            "小型射弹枪 = mini-slugger",
            "小型射弹炮塔 = mini-slugger turret",
            // ThingDefs_Buildings\Buildings_Mech_Turrets.xml
            "自动迫击炮 = auto-mortar",
            "轻型电荷冲击炮 = light charge blaster",
            "自动电荷冲击炮塔 = auto charge turret",
            "自动地狱火加农炮塔 = auto inferno turret",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "远古低温休眠舱 = ancient cryptosleep casket",
            "远行队牵引点 = caravan hitching spot",
            "离洞绳 = cave exit",
            "通讯台 = comms console",
            "低温休眠舱 = cryptosleep casket",
            "延迟触发器 = delayed effecter spawner",
            "卵箱 = egg box",
            "泡沫灭火器 = firefoam popper",
            "坟墓 = grave",
            "地质扫描仪 = ground-penetrating scanner",
            "远距离矿物扫描仪 = long-range mineral scanner",
            "婚礼举办点 = marriage spot",
            "排水泵 = moisture pump",
            "多元分析仪 = multi-analyzer",
            "轨道交易信标 = orbital trade beacon",
            "聚会举办点 = party spot",
            "畜栏标牌 = pen marker",
            "运输舱发射器 = pod launcher",
            "棺材 = sarcophagus",
            "宏伟石碑 = grand stele",
            "大型石碑 = large stele",
            "工具柜 = tool cabinet",
            "运输舱 = transport pod",
            "生命体征监测仪 = vitals monitor",
            // ThingDefs_Buildings\Buildings_MusicalInstruments.xml
            "未完成的乐器 = unfinished musical instrument",
            // ThingDefs_Buildings\Buildings_Power.xml
            "化合燃料发电机 = chemfuel powered generator",
            "隐藏电缆 = hidden conduit",
            "电缆 = power conduit",
            "电力开关 = power switch",
            "水轮发电机 = watermill generator",
            "防水电缆 = waterproof conduit",
            "木柴发电机 = wood-fired generator",
            // ThingDefs_Buildings\Buildings_Production.xml
            "精炼设备 = biofuel refinery",
            "酿造台 = brewery",
            "屠宰点 = butcher spot",
            "手工加工点 = crafting spot",
            "深钻井 = deep drill",
            "药物实验台 = drug lab",
            "火化炉（电力） = electric crematorium",
            "熔炼器（电力） = electric smelter",
            "锻造台（电力） = electric smithy",
            "炉灶（电力） = electric stove",
            "裁缝台（电力） = electric tailor bench",
            "精密装配台 = fabrication bench",
            "发酵桶 = fermenting barrel",
            "锻造台（燃料） = fueled smithy",
            "炉灶（燃料） = fueled stove",
            "裁缝台（手工） = hand tailor bench",
            "高级研究台 = hi-tech research bench",
            "进料口 = hopper",
            "水栽培植物盆 = hydroponics basin",
            "营养膏合成机 = nutrient paste dispenser",
            "基础研究台 = simple research bench",
            "艺创台 = art bench",
            "切石桌 = stonecutter's table",
            // ThingDefs_Buildings\Buildings_Security.xml
            "路障 = barricade",
            "沙袋 = sandbags",
            "简易反粒子弹头陷阱 = IED antigrain warhead trap",
            "简易EMP陷阱 = IED EMP trap",
            "简易泡沫灭火陷阱 = IED firefoam trap",
            "简易炸弹陷阱 = IED trap",
            "简易燃烧陷阱 = IED incendiary trap",
            "简易烟雾陷阱 = IED smoke trap",
            "尖刺陷阱 = spike trap",
            // ThingDefs_Buildings\Buildings_Security_Turrets.xml
            "迫击炮 = mortar",
            "自动加农炮 = autocannon",
            "小型机枪 = mini-turret gun",
            "集群火箭发射器 = rocketswarm tube",
            "泡沫喷射器 = foam sprayer",
            "铀弹加农炮 = uranium slug cannon",
            "自动加农炮塔 = autocannon turret",
            "泡沫喷射塔 = foam turret",
            "小型自动机枪塔 = mini-turret",
            "集群火箭发射塔 = rocketswarm launcher",
            "铀弹加农炮塔 = uranium slug turret",
            // ThingDefs_Buildings\Buildings_Ship.xml
            "飞船结构梁 = ship structural beam",
            "飞船电脑核心 = ship computer core",
            "飞船低温休眠舱 = ship cryptosleep casket",
            "飞船推进器 = ship engine",
            "飞船反应堆 = ship reactor",
            "集成传感器 = sensor cluster",
            // ThingDefs_Buildings\Buildings_Special.xml
            "无限反应釜 = infinite chemreactor",
            "心灵放射器 = psychic emanator",
            "虚空电池 = vanometric power cell",
            // ThingDefs_Buildings\Buildings_Structure.xml
            "帷幔 = animal flap",
            "自动门 = autodoor",
            "支撑柱 = column",
            "栅栏 = fence",
            "栅栏门 = fence gate",
            "豪华大门 = ornate door",
            // ThingDefs_Buildings\Buildings_Temperature.xml
            "制冷机 = cooler",
            "加热器 = heater",
            "蒸发制冷器 = passive cooler",
            "通风孔 = vent",
            // ThingDefs_Items\Items_Exotic.xml
            "人格核心 = persona core",
            "象牙 = elephant tusk",
            "治愈机械液 = healer mech serum",
            "复活机械液 = resurrector mech serum",
            "科技核心 = techprof subpersona core",
            "敲击兽角 = thrumbo horn",
            // ThingDefs_Items\Items_Food.xml
            "粗饲料 = kibble",
            "精致食物 = fine meal",
            "精致肉食 = carnivore fine meal",
            "精致素食 = vegetarian fine meal",
            "奢侈食物 = lavish meal",
            "奢侈肉食 = carnivore lavish meal",
            "奢侈素食 = vegetarian lavish meal",
            "营养膏 = nutrient paste meal",
            "简单食物 = simple meal",
            "包装生存食物 = packaged survival meal",
            "干肉饼 = pemmican",
            // ThingDefs_Items\Items_Resource_AnimalProduct.xml
            "鹤鸵蛋（已受精） = cassowary egg (fert.)",
            "鹤鸵蛋（未受精） = cassowary egg (unfert.)",
            "鸡蛋（已受精） = chicken egg (fert.)",
            "鸡蛋（未受精） = chicken egg (unfert.)",
            "眼镜蛇蛋（已受精） = cobra egg (fert.)",
            "眼镜蛇蛋（未受精） = cobra egg (unfert.)",
            "鸭蛋（已受精） = duck egg (fert.)",
            "鸭蛋（未受精） = duck egg (unfert.)",
            "鸸鹋蛋（已受精） = emu egg (fert.)",
            "鸸鹋蛋（未受精） = emu egg (unfert.)",
            "鹅蛋（已受精） = goose egg (fert.)",
            "鹅蛋（未受精） = goose egg (unfert.)",
            "鬣蜥蛋（已受精） = iguana egg (fert.)",
            "鬣蜥蛋（未受精） = iguana egg (unfert.)",
            "鸵鸟蛋（已受精） = ostrich egg (fert.)",
            "鸵鸟蛋（未受精） = ostrich egg (unfert.)",
            "乌龟蛋（已受精） = tortoise egg (fert.)",
            "乌龟蛋（未受精） = tortoise egg (unfert.)",
            "火鸡蛋（已受精） = turkey egg (fert.)",
            "火鸡蛋（未受精） = turkey egg (unfert.)",
            "虫胶 = insect jelly",
            "头颅 = skull",
            // ThingDefs_Items\Items_Resource_Manufactured.xml
            "化合燃料 = chemfuel",
            "零部件 = component",
            "闪耀世界医药 = glitterworld medicine",
            "中性胺 = neutroamine",
            "加固炮管 = reinforced barrel",
            // ThingDefs_Items\Items_Resource_RawPlant.xml
            "干草 = hay",
            "精神叶 = psychoid leaves",
            "龙舌兰果 = agave fruit",
            "莓果 = berries",
            "玉米 = corn",
            "菌菇 = raw fungus",
            "啤酒花 = hops",
            "土豆 = potatoes",
            "稻米 = rice",
            "大麻叶 = smokeleaf leaves",
            // ThingDefs_Items\Items_Resource_Shell.xml
            "反粒子弹头 = antigrain warhead",
            "EMP弹 = EMP shell",
            "泡沫灭火弹 = firefoam shell",
            "高爆弹 = high-explosive shell",
            "燃烧弹 = incendiary shell",
            "烟雾弹 = smoke shell",
            // ThingDefs_Items\Items_Resource_Stuff.xml
            "魔菇布 = devilstrand",
            "超织物 = hyperweave",
            "合成纤维 = synthread",
            "原木 = wood",
            "羊驼毛 = alpaca wool",
            "野牛毛 = bison wool",
            "大地懒毛 = megasloth wool",
            "雪牛毛 = muffalo wool",
            "羊毛 = sheep wool",
            // ThingDefs_Items\Items_Resource_Stuff_Leather.xml
            "熊皮 = bearskin",
            "鸟皮 = birdskin",
            "蓝色毛皮 = bluefur",
            "驼皮 = camelhide",
            "栗鼠皮 = chinchilla fur",
            "狗皮 = dog leather",
            "象皮 = elephant leather",
            "狐皮 = foxfur",
            "豚鼠皮 = guinea pig fur",
            "厚重毛皮 = heavy fur",
            "人皮 = human leather",
            "轻薄皮革 = lightleather",
            "蜥蜴皮 = lizardskin",
            "豹皮 = panthera fur",
            "杂皮 = patchleather",
            "猪皮 = pigskin",
            "普通皮革 = plainleather",
            "犀牛皮 = rhinoceros leather",
            "敲击兽皮 = thrumbofur",
            "狼皮 = wolfskin",
            // ThingDefs_Misc\Apparel_Belts.xml
            "护盾腰带 = shield belt",
            // ThingDefs_Misc\Apparel_Headgear.xml
            "斥候头盔 = recon helmet",
            "圆顶礼帽 = bowler hat",
            "防毒口罩 = face mask",
            "牛仔帽 = cowboy hat",
            "兜帽 = hood",
            "海军头盔 = marine helmet",
            "心灵防护头盔 = psychic foil helmet",
            "简易头盔 = simple helmet",
            "部落头饰 = tribal headdress",
            "御寒帽 = tuque",
            "战争面具 = war mask",
            "面罩 = veil",
            // ThingDefs_Misc\Apparel_Packs.xml
            "消防背包 = firefoam pop pack",
            "烟罐背包 = smokepop pack",
            // ThingDefs_Misc\Apparel_Utility.xml
            "心灵错乱枪 = psychic insanity lance",
            "心灵冲击枪 = psychic shock lance",
            // ThingDefs_Misc\Apparel_Various.xml
            "斥候装甲 = recon armor",
            "T恤衫 = T-shirt",
            "披肩 = cape",
            "防尘大衣 = duster",
            "防弹夹克 = flak jacket",
            "防弹裤 = flak pants",
            // ThingDefs_Misc\Various_Stone.xml
            "花岗岩砖 = granite blocks",
            "石灰岩砖 = limestone blocks",
            "大理石砖 = marble blocks",
            "砂岩砖 = sandstone blocks",
            "板岩砖 = slate blocks",
            "花岗岩块 = granite chunk",
            "石灰岩块 = limestone chunk",
            "大理石块 = marble chunk",
            "砂岩块 = sandstone chunk",
            "钢渣块 = steel slag chunk",
            "板岩块 = slate chunk",
            "花岗岩 = granite",
            "石灰岩 = limestone",
            "大理石 = marble",
            "砂岩 = sandstone",
            "板岩 = slate",
            "光滑的花岗岩 = smoothed granite",
            "光滑的石灰岩 = smoothed limestone",
            "光滑的大理石 = smoothed marble",
            "光滑的砂岩 = smoothed sandstone",
            "光滑的板岩 = smoothed slate",
            // ThingDefs_Misc\Weapons\Breach.xml
            "破墙斧 = breach axe",
            // ThingDefs_Misc\Weapons\MeleeMedieval.xml
            "短剑 = gladius",
            "长剑 = longsword",
            // ThingDefs_Misc\Weapons\MeleeNeolithic.xml
            "短矛 = ikwa",
            "匕首 = knife",
            // ThingDefs_Misc\Weapons\RangedIndustrial.xml
            "突击步枪 = assault rifle",
            "自动手枪 = autopistol",
            "栓动步枪 = bolt-action rifle",
            "链式霰弹枪 = chain shotgun",
            "EMP发射器 = EMP launcher",
            "重型冲锋枪 = heavy SMG",
            "燃烧弹发射器 = incendiary launcher",
            "冲锋手枪 = machine pistol",
            "速射机枪 = minigun",
            "泵动霰弹枪 = pump shotgun",
            "左轮手枪 = revolver",
            "烟雾弹发射器 = smoke launcher",
            // ThingDefs_Misc\Weapons\RangedIndustrialConsumable.xml
            "末日火箭发射器 = doomsday rocket launcher",
            "三重火箭发射器 = triple rocket launcher",
            // ThingDefs_Misc\Weapons\RangedIndustrialGrenades.xml
            "EMP手榴弹 = EMP grenades",
            "破片手榴弹 = frag grenades",
            // ThingDefs_Misc\Weapons\RangedNeolithic.xml
            "巨弓箭矢 = greatbow arrow",
            "反曲弓箭矢 = recurve bow arrow",
            "短弓箭矢 = shortbow arrow",
            "巨弓 = greatbow",
            "反曲弓 = recurve bow",
            "短弓 = short bow",
            "重标枪 = pila",
            // ThingDefs_Misc\Weapons\RangedSpacer.xml
            "电荷标枪 = charge lance",
            "电荷步枪 = charge rifle",
            // ThingDefs_Misc\Weapons\RangedSpecial.xml
            "轨道轰炸靶向器 = orbital bombardment targeter",
            "轨道能量束靶向器 = orbital power beam targeter",
            "龙卷风靶向器 = tornado generator",
            // ThingDefs_Misc\Weapons\Weapons_Breach.xml
            "破城炮 = thump cannon",
            // ThingDefs_Plants\Plants_Cave.xml
            "萤蕈 = agarilux",
            "萤苔 = bryolux",
            "光屎菇 = glowstool",
            // ThingDefs_Plants\Plants_Special.xml
            "烧毁的树桩 = burned stump",
            "砍断的树桩 = chopped stump",
            "染料 = dye",
            "粉碎的树桩 = smashed stump",
            // Royalty
            // ThingDefs_Buildings\Buildings_Exotic.xml
            "护盾投射仪 = burnout low-shield",
            // ThingDefs_Buildings\Buildings_Furniture.xml
            "火盆 = brazier",
            "屏风 = drape",
            "宝座 = meditation throne",
            // ThingDefs_Buildings\Buildings_Mech.xml
            "蚀叶器 = defoliator",
            "不稳定能量电池 = unstable power cell",
            // ThingDefs_Buildings\Buildings_Mech_Activators.xml
            "定时激活器 = count-down activator",
            "探测激活器 = proximity activator",
            // ThingDefs_Buildings\Buildings_Mech_ShieldGenerators.xml
            "机械低角护盾 = mech low-shield",
            "机械高角护盾 = mech high-shield",
            // ThingDefs_Buildings\Buildings_Mech_Spawners.xml
            "机械孕育器 = mech birther",
            "机械舱 = mech capsule",
            "机械空投信标 = mech drop beacon",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "法石 = animus stone",
            "冥想点 = meditation spot",
            "大型自然圣地 = large nature shrine",
            "小型自然圣地 = small nature shrine",
            "飞船着陆信标 = ship landing beacon",
            // ThingDefs_Buildings\Buildings_MusicalInstruments.xml
            "竖琴 = harp",
            "大键琴 = harpsichord",
            "钢琴 = piano",
            "未完成的钢琴 = unfinished piano",
            // ThingDefs_Misc\Apparel_Royal.xml
            "紧身胸衣 = corset",
            "淑女帽 = ladies hat",
            "褶边礼服衬衫 = formal shirt",
            // ThingDefs_Misc\Apparel_Various.xml
            "圣装斥候头盔 = prestige recon helmet",
            "圣装海军头盔 = prestige marine helmet",
            "圣装海军装甲 = prestige marine armor",
            "圣装斥候装甲 = prestige recon armor",
            "枪械联控器 = gunlink",
            // ThingDefs_Misc\Weapons\MeleeBladelink.xml
            "Δ'单分子剑 = persona monosword",
            "Δ'等离子剑 = persona plasmasword",
            "Δ'宙斯锤 = persona zeushammer",
            // ThingDefs_Misc\Weapons\MeleeMedieval.xml
            "战锤 = warhammer",
            // ThingDefs_Misc\Weapons\OrbitalWeapons.xml
            "机械集群靶向器 = orbital mech cluster targeter",
            // Ideology
            // ThingDefs_Buildings\Buildings_Art.xml
            "可怖的雕像 = terror sculpture",
            // ThingDefs_Buildings\Buildings_Exotic.xml
            "太空无人机 = spacedrone",
            // ThingDefs_Buildings\Buildings_Ideo.xml
            "大型祭坛 = large altar",
            "中型祭坛 = medium altar",
            "小型祭坛 = small altar",
            "塑形舱 = biosculpter pod",
            "烟壶 = burnbong",
            "全人宴 = cannibal platter",
            "微光菌炬 = fungus darktorch",
            "木雕 = effigy",
            "符号图像 = ideogram",
            "香炉 = incense shrine",
            "神经超频装置 = neural supercharger",
            "柴堆 = pyre",
            "仪式举办点 = ritual spot",
            "献祭旗 = sacrificial flag",
            "速眠装置 = sleep accelerator",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "散烟器 = autobong",
            "木鼓 = drum",
            "树精茧 = dryad cocoon",
            "治愈茧 = dryad healing pod",
            "母树荚种 = gaumaker pod",
            "刑笼 = gibbet cage",
            "跪枕 = kneel pillow",
            "跪垫 = kneel sheet",
            "讲台 = lectern",
            "灯球 = lightball",
            "音响 = loudspeaker",
            "长凳 = pew",
            "景盆 = bonsai pot",
            "圣物展台 = reliquary",
            "枭示 = skullspike",
            "平板床 = slab bed",
            "双人平板床 = slab double bed",
            "梳妆台 = styling station",
            // ThingDefs_Buildings\Buildings_Special.xml
            "超凡枢纽核心 = archonexus core",
            "超凡结构塔 = archotech tower",
            "宏伟超凡结构 = grand archotech structure",
            "超凡主体结构 = major archotech structure",
            // ThingDefs_Misc\Apparel_Headgear.xml
            "威权帽 = authority cap",
            "箬帽 = shadecone",
            "壳帽 = slicecap",
            // ThingDefs_Misc\Apparel_Various.xml
            "束缚带 = slave body strap",
            "布卡罩袍 = burka",
            // ThingDefs_Plants\Plants_Special.xml
            "砍断的母树树桩 = chopped gauranlen stump",
            "母树种子 = Gauranlen seed",
            "粉碎的母树树桩 = smashed gauranlen stump",
            // Biotech
            // ThingDefs_Buildings\Buildings_Deathrest.xml
            "死眠加速器 = deathrest accelerator",
            "死眠棺材 = deathrest casket",
            "糖苷疾行泵 = glucosoid pump",
            "血原增幅器 = hemogen amplifier",
            "血液提纯泵 = hemopump",
            "心灵增流泵 = psychofluid pump",
            // ThingDefs_Buildings\Buildings_Furniture.xml
            "婴儿装饰品 = baby decoration",
            "婴儿睡眠点 = baby sleeping spot",
            "黑板 = blackboard",
            "婴儿床 = crib",
            "课桌 = school desk",
            "玩具盒 = toy box",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "频带节点 = band node",
            "射频天线 = mechband antenna",
            "基因装配器 = gene assembler",
            "基因库 = gene bank",
            "基因提取器 = gene extractor",
            "基因处理器 = gene processor",
            "培育舱 = growth vat",
            "碟形天线 = mechband dish",
            "机械超频仪 = mech booster",
            "清污泵 = pollution pump",
            "血光火把 = blood torch",
            "坠毁的机械师飞船 = crashed mechanitor ship",
            "排污发电机 = toxifier generator",
            "简易毒气陷阱 = IED tox trap",
            "垃圾分解器 = wastepack atomizer",
            // ThingDefs_Buildings\Buildings_Production.xml
            "大型机械培育器 = large mech gestator",
            "机械培育器 = mech gestator",
            "次核编译器 = subcore encoder",
            "裂解扫描仪 = subcore ripscanner",
            "差分扫描仪 = subcore softscanner",
            // ThingDefs_Buildings\Buildings_Rechargers.xml
            "机械充电站 = mech recharger",
            "大型机械充电站 = large mech recharger",
            // ThingDefs_Items\Items_Food.xml
            "婴儿食物 = baby food",
            "血原包 = hemogen pack",
            // ThingDefs_Items\Items_Resource_Manufactured.xml
            "毒气弹 = tox shell",
            "次生核心（基础） = basic subcore",
            "次生核心（高级） = high subcore",
            "次生核心（标准） = standard subcore",
            "有毒垃圾 = toxic wastepack",
            // ThingDefs_Items\Items_Resources_RawPlant.xml
            "毒薯 = toxipotatoes",
            // ThingDefs_Items\Items_Various.xml
            "超凡胶囊 = archite capsule",
            "胚胎 = embryo",
            "卵细胞 = ovum",
            "信号转发器 = mechanoid transponder",
            "异种胚芽 = xenogerm",
            // ThingDefs_Misc\Apparel_Child.xml
            "儿童连衫裤 = kid romper",
            // ThingDefs_Misc\Apparel_Headgear.xml
            "无线耳机 = airwire headset",
            "矩阵耳机 = array headset",
            "集成耳机 = integrator headset",
            // ThingDefs_Misc\Apparel_Packs.xml
            "数控背包 = control pack",
            "毒气背包 = tox pack",
            // ThingDefs_Misc\Apparel_Various.xml
            "重型弹药挎包 = heavy bandolier",
            "肩带 = sash",
            // ThingDefs_Misc\Weapons\RangedIndustrial.xml
            "毒气手榴弹 = tox grenades",
            // ThingDefs_Plants\Plants_Special.xml
            "砍断的粹树桩 = chopped polux stump",
            "粹树种子 = polux seed",
            "粉碎的粹树桩 = smashed polux stump",
            // Anomaly
            // ThingDefs_Buildings\Buildings_Misc.xml
            "大气升温器 = atmospheric heater",
            "延迟苏醒的金属怪形 = delayed metalhorror emerge",
            "泥土魔方雕塑 = dirt cube sculpture",
            "电子阻滞器 = electric inhibitor",
            "地绘 = floor etching",
            "狂热诱发器 = frenzy inducer",
            "灰盒 = gray box",
            "战术炮塔机枪 = tactical turret gun",
            "收容平台 = holding platform",
            "收容点 = holding spot",
            "夜光柱 = noctolith",
            "坑洞 = pit burrow",
            "正在塌陷的地面 = underground emergence",
            "巨坑 = pit gate",
            "潜近探测器 = proximity detector",
            "沙子魔方雕塑 = sand cube sculpture",
            "废料魔方雕塑 = scrap cube sculpture",
            "安全大门 = security door",
            "碎片阻滞器 = shard inhibitor",
            "睡眠抑制器 = sleep suppressor",
            "石制魔方雕塑 = stone cube sculpture",
            "简易死灵陷阱 = IED deadlife trap",
            "战术炮塔 = tactical turret",
            // ThingDefs_Buildings\Buildings_Power.xml
            "汲电器 = electroharvester",
            // ThingDefs_Buildings\Buildings_Production.xml
            "活铁采集器 = bioferrite harvester",
            "活铁塑造台 = bioferrite shaper",
            "血清实验台 = serum lab",
            // ThingDefs_Items\Items_Resource_Manufactured.xml
            "思滞血清 = mind-numb serum",
            "死灵弹 = deadlife shell",
            // ThingDefs_Items\Items_Resource_Stuff.xml
            "活铁 = bioferrite",
            "灰质 = gray",
            "骇人皮革 = dread leather",
            // ThingDefs_Items\Items_Various.xml
            "神经组织块 = fleshmass neural lump",
            "金色魔方 = golden cube",
            "灰色血肉样本 = gray flesh sample",
            "扭曲肉 = twisted meat",
            "巨石碎块 = monolith fragment",
            "幽魂肉块 = revenant flesh chunk",
            "幽魂脊椎 = revenant spine",
            "暗黑超凡碎片 = shard",
            // ThingDefs_Misc\Apparel_Packs.xml
            "眩光照明弹 = disruptor flare",
            "炮塔背包胶囊 = turret pack capsule",
            // ThingDefs_Misc\Apparel_Utility.xml
            "生物突变枪 = biomutation lance",
            "碎片错乱枪 = shard insanity lance",
            "碎片冲击枪 = shard shock lance",
            // ThingDefs_Misc\Weapons\Weapons_RangedHoraxian.xml
            "麻痹毒弩 = nerve spiker",
            "麻痹毒刺 = nerve spike",
            // ThingDefs_Plants\Plants_Special.xml
            "砍断的厄兆噬树桩 = chopped harbinger stump",
            "厄兆噬树种子 = harbinger seed",
            "粉碎的厄兆噬树桩 = smashed harbinger stump",
            // Odyssey
            // ThingDefs_Buildings\Buildings_Art.xml
            "雕像 = statue",
            // ThingDefs_Buildings\Buildings_Furniture.xml
            "儿童服装架 = kid outfit stand",
            "服装架 = outfit stand",
            // ThingDefs_Buildings\Buildings_Gravship.xml
            "小型化合燃料箱 = small chemfuel tank",
            "燃料优化器 = fuel optimizer",
            "逆重锚 = grav anchor",
            "逆重引擎 = grav engine",
            "逆重力场延展器 = grav field extender",
            "逆重飞船舱壁 = gravship hull",
            "大型化合燃料箱 = large chemfuel tank",
            "大型推进器 = large thruster",
            "飞船控制台 = pilot console",
            "机械族飞船残骸 = mechanoid ship chunk",
            "信号干扰器 = signal jammer",
            "小型推进器 = small thruster",
            // ThingDefs_Buildings\Buildings_Misc.xml
            "远古防爆门 = ancient blast door",
            "远古炸药箱 = ancient explosives crate",
            "加固墙 = fortified wall",
            "远古逆重引擎 = ancient grav engine",
            "远古逆重反应堆 = ancient grav reactor",
            "远古仓库入口 = ancient stockpile entrance",
            "远古仓库出口 = ancient stockpile exit",
            "远古采矿炸药 = ancient mining charge",
            "远古安保终端 = ancient security terminal",
            "远古环境改造装置 = ancient terraformer",
            "远古运输舱 = ancient transport pod",
            "远古上行链路 = ancient uplink",
            "反舰射线炮 = anticraft beam",
            "主脑核心 = cerebrex core",
            "被毁的主脑核心 = destroyed cerebrex core",
            "主脑稳定器 = cerebrex stabilizer",
            "蝗虫茧 = locust cocoon",
            "卵囊 = egg sac",
            "高斯炮 = gauss cannon",
            "机械运输舱 = mechanoid drop pod",
            "机械处理器 = mechanoid processor",
            "机械主巢孕育器 = mechhive birther",
            "机械阵列桩 = mech pylon",
            "机械族中继器 = mechanoid relay",
            "坠毁的机械族中继器 = crashed mechanoid relay",
            "中继稳定器 = relay stabilizer",
            "载客穿梭机 = passenger shuttle",
            "勘测扫描仪 = surveying scanner",
            // ThingDefs_Buildings\Buildings_Orbital.xml
            "轨道扫描仪 = orbital scanner",
            "氧气泵 = oxygen pump",
            "真空屏障 = vac barrier",
            // ThingDefs_Buildings\Buildings_Security.xml
            "猎手陷阱 = hunter trap",
            "胡蜂陷阱 = wasp trap",
            // ThingDefs_Buildings\Buildings_Security_Turrets.xml
            "远古守卫炮塔机枪 = ancient defender turret gun",
            "远古守卫炮塔 = ancient defender turret",
            // ThingDefs_Items\Items_Exotic.xml
            "阿尔法敲击兽角 = alpha thrumbo horn",
            "乳齿象牙 = mastodon tusk",
            "感知催化剂 = sentience catalyst",
            // ThingDefs_Items\Items_Resource_AnimalProduct.xml
            "短吻鳄蛋（已受精） = alligator egg (fert.)",
            "短吻鳄蛋（未受精） = alligator egg (unfert.)",
            "蓝鸲蛋（已受精） = bluebird egg (fert.)",
            "蓝鸲蛋（未受精） = bluebird egg (unfert.)",
            "乌鸦蛋（已受精） = crow egg (fert.)",
            "乌鸦蛋（未受精） = crow egg (unfert.)",
            "火烈鸟蛋（已受精） = flamingo egg (fert.)",
            "火烈鸟蛋（未受精） = flamingo egg (unfert.)",
            "苍鹭蛋（已受精） = heron egg (fert.)",
            "苍鹭蛋（未受精） = heron egg (unfert.)",
            "金刚鹦鹉蛋（已受精） = macaw egg (fert.)",
            "金刚鹦鹉蛋（未受精） = macaw egg (unfert.)",
            "巨蜥蛋（已受精） = monitor lizard egg (fert.)",
            "巨蜥蛋（未受精） = monitor lizard egg (unfert.)",
            "孔雀蛋（已受精） = peafowl egg (fert.)",
            "孔雀蛋（未受精） = peafowl egg (unfert.)",
            "企鹅蛋（已受精） = penguin egg (fert.)",
            "企鹅蛋（未受精） = penguin egg (unfert.)",
            "鹌鹑蛋（已受精） = quail egg (fert.)",
            "鹌鹑蛋（未受精） = quail egg (unfert.)",
            "海龟蛋（已受精） = sea turtle egg (fert.)",
            "海龟蛋（未受精） = sea turtle egg (unfert.)",
            "麻雀蛋（已受精） = sparrow egg (fert.)",
            "麻雀蛋（未受精） = sparrow egg (unfert.)",
            "天鹅蛋（已受精） = swan egg (fert.)",
            "天鹅蛋（未受精） = swan egg (unfert.)",
            "秃鹫蛋（已受精） = vulture egg (fert.)",
            "秃鹫蛋（未受精） = vulture egg (unfert.)",
            "乳齿象毛 = mastodon wool",
            "麝牛毛 = muskox wool",
            // ThingDefs_Items\Items_Resource_Fish.xml
            "鲈鱼 = bass",
            "青鱼 = bluefish",
            "鲶鱼 = catfish",
            "鳕鱼 = cod",
            "角鲨 = dogfish",
            "比目鱼 = flounder",
            "霜鱼 = frostfish",
            "孔雀鱼 = guppy",
            "马林鱼 = marlin",
            "食人鱼 = piranha",
            "三文鱼 = salmon",
            "罗非鱼 = tilapia",
            "毒鱼 = toxfish",
            "金枪鱼 = tuna",
            // ThingDefs_Items\Items_Resource_Misc.xml
            "逆重板 = gravlite panel",
            "穿梭机引擎 = shuttle engine",
            // ThingDefs_Items\Items_Resource_Stuff.xml
            "黑曜石 = obsidian",
            // ThingDefs_Items\Items_Resource_Stuff_Leather.xml
            "阿尔法敲击兽皮 = thrumbomane",
            "犰狳皮 = armadillo leather",
            "河马皮 = hippo leather",
            "乳齿象皮 = mastodon leather",
            "水貂皮 = mink fur",
            "海豹皮 = sealskin",
            // ThingDefs_Misc\Apparel_Packs.xml
            "主脑节点 = cerebrex node",
            "猎手背包胶囊 = hunter pack capsule",
            // ThingDefs_Misc\Weapons\Ranged_Spacer.xml
            "脉冲射线炮 = beam repeater",
            // ThingDefs_Plants\Plants_Special.xml
            "源壤古树种子 = archean seed",
            "砍断的源壤古树桩 = chopped Archean stump",
            "粉碎的源壤古树桩 = smashed Archean stump",
        };

        private const string BuiltInVersionMark = "# 内置词条版本: 2";

        private const string FileHeader = "# RimAiVinci 提示词词典\n" +
            "# 每行一条：原词 = 英文短画面词，# 开头为注释。\n" +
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
                            HashSet<string> existingKeys = new HashSet<string>(parsed.Select(kv => kv.Key), StringComparer.OrdinalIgnoreCase);
                            foreach (KeyValuePair<string, string> kv in ParseLines(BuiltInLines))
                            {
                                if (existingKeys.Add(kv.Key)) parsed.Add(kv);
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
