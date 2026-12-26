// 由本地化脚本生成：把 Boss Room 界面上的英文静态文本替换为中文，并创建中文 TMP 字体回退。
// 菜单入口：Boss Room/中文本地化/...
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

public static class BossRoomChineseLocalization
{
    const string k_SourceFontPath = "Assets/Fonts/NotoSansSC-Regular.otf";
    const string k_FontAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/NotoSansSC SDF.asset";
    const string k_FontName = "NotoSansSC SDF";
    const string k_TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

    // 界面静态文本（TMP_Text / 旧版 UI.Text / 提示框）英文 -> 中文
    static readonly Dictionary<string, string> k_Map = new Dictionary<string, string>
    {
            { "Start with Lobby", "通过大厅开始" },
            { "Start with Direct IP", "通过 IP 直连开始" },
            { "Change Profile", "切换档案" },
            { "Create Lobby", "创建大厅" },
            { "Create a new lobby...", "创建新的大厅..." },
            { "Join an existing lobby...", "加入已存在的大厅..." },
            { "Lobby List", "大厅列表" },
            { "Create", "创建" },
            { "Quick Join", "快速加入" },
            { "Private", "私人" },
            { "Relay", "中继" },
            { "Room", "房间" },
            { "no lobbies", "暂无可加入的大厅" },
            { "Enter lobby code...", "输入大厅代码..." },
            { "Enter your lobby name...", "输入大厅名称..." },
            { "IP", "IP" },
            { "PHOTON RELAY", "PHOTON 中继" },
            { "UNITY RELAY", "UNITY 中继" },
            { "Join with IP", "通过 IP 加入" },
            { "Host with IP", "通过 IP 创建主机" },
            { "Join an existing host...", "加入已存在的主机..." },
            { "Create a new host...", "创建新的主机..." },
            { "Input the Host IP", "输入主机 IP" },
            { "Input listen IP (local: 127.0.0.1, public: 0.0.0.0)", "输入监听 IP（本地：127.0.0.1，公网：0.0.0.0）" },
            { "IP Address", "IP 地址" },
            { "PORT", "端口" },
            { "Your Name:", "你的名字：" },
            { "Displayed Name", "显示名称" },
            { "Join", "加入" },
            { "Host", "主机" },
            { "CANCEL", "取消" },
            { "Cancel", "取消" },
            { "OK", "确定" },
            { "Confirm", "确认" },
            { "Start", "开始" },
            { "Connecting...", "连接中..." },
            { "Select a profile or create a new one", "请选择档案或创建新档案" },
            { "No profiles found. Use the input field below to create a new profile", "未找到档案。请在下方输入框中输入名称创建新档案" },
            { "Create New Profile", "创建新档案" },
            { "New Profile Name", "新档案名称" },
            { "Profile Name", "档案名称" },
            { "Choose your class:", "选择你的职业：" },
            { "Choose your hero!", "选择你的英雄！" },
            { "Seating players...", "正在安排座位..." },
            { "Waiting for other players...", "正在等待其他玩家..." },
            { "Welcome!", "欢迎！" },
            { "READY!", "准备就绪！" },
            { "Join Code:", "加入码：" },
            { "Copy to clipboard", "复制到剪贴板" },
            { "Game Starting...", "游戏即将开始..." },
            { "<b>Get Ready!</b> Game Is Starting!", "<b>准备好了！</b>游戏即将开始！" },
            { "<b>An Error occurred!</b> Please restart the game client and try again to connect.", "<b>发生错误！</b>请重启游戏客户端后再尝试连接。" },
            { "Player name", "玩家名称" },
            { "Player Name", "玩家名称" },
            { "Hero Name", "英雄名称" },
            { "Ally Name", "队友名称" },
            { "Tank", "坦克" },
            { "Silly Hobbit", "小霍比特人" },
            { "Ability 1", "技能 1" },
            { "Ability 2", "技能 2" },
            { "Ability 3", "技能 3" },
            { "Hero Actions", "英雄技能" },
            { "Primary Attack", "普通攻击" },
            { "Move / Target", "移动 / 瞄准" },
            { "Zoom", "缩放" },
            { "PAUSE", "暂停" },
            { "Try to defeat the boss!", "试着击败 Boss！" },
            { "Open/close the Emote panel", "打开/关闭表情面板" },
            { "SKILL 1", "技能 1" },
            { "SKILL 2", "技能 2" },
            { "ATTACK", "攻击" },
            { "EMOTE!", "表情！" },
            { "CHEER", "欢呼" },
            { "DANCE", "跳舞" },
            { "SIT", "坐下" },
            { "WAVE", "挥手" },
            { "btn1", "按键 1" },
            { "btn2", "按键 2" },
            { "btn3", "按键 3" },
            { "Loading...", "加载中..." },
            { "Scene Name", "场景名称" },
            { "YOU WON!", "你赢了！" },
            { "TRY AGAIN", "重试" },
            { "Play Again", "再来一局" },
            { "RETURN TO MENU", "返回主菜单" },
            { "Waiting on Host to Play Again", "等待主机开始下一局" },
            { "Music Volume", "音乐音量" },
            { "Overall Volume", "总音量" },
            { "Settings", "设置" },
            { "Return to Menu?", "返回菜单？" },
            { "Exit Game?", "退出游戏？" },
            { "Debug cheats", "调试作弊" },
            { "Destroy / Repair Portals", "摧毁 / 修复传送门" },
            { "Heal Player", "治疗玩家" },
            { "Kill Target", "击杀目标" },
            { "Kill All Enemies", "击杀所有敌人" },
            { "Spawn Boss", "生成 Boss" },
            { "Spawn Imp", "生成小恶魔" },
            { "Toggle Door", "开关门" },
            { "Toggle God Mode", "无敌模式开关" },
            { "Toggle Super Speed", "超级加速开关" },
            { "Toggle Teleport Mode", "传送模式开关" },
            { "Trigger Lag Spike", "触发延迟尖峰" },
            { "Go To PostGame", "进入结算界面" },
            { "Network Simulator", "网络模拟器" },
            { "Current Scenario:", "当前网络场景：" },
            { "Current Simulation Preset:", "当前模拟预设：" },
            { "Lag Spike Duration (ms):", "延迟尖峰时长（毫秒）：" },
            { "Disconnect", "断开连接" },
            { "Option A", "选项 A" },
            { "To open/close this window, use the '/' key, or on mobile devices use 4 fingers at once", "按 “/” 键可打开或关闭此窗口；在移动设备上请同时使用 4 根手指" },
            { "To open/close this window, use the 'Tab' key, or on mobile devices use 5 fingers at once", "按 “Tab” 键可打开或关闭此窗口；在移动设备上请同时使用 5 根手指" },
            { "Unity Gaming Services ProjectID not set up. Click the Readme file in the Assets Folder within the Project window in-editor to follow \"How to set up Unity Gaming Services\"", "尚未设置 Unity Gaming Services 的项目 ID。请在编辑器的 Project 窗口中打开 Assets 文件夹里的 Readme 文件，按其中“如何为项目配置 Unity Gaming Services”的说明操作" },
    };

    // GameData 资产里的 DisplayedName / Description 英文 -> 中文
    static readonly Dictionary<string, string> k_GameData = new Dictionary<string, string>
    {
            { "ARCHER", "弓箭手" },
            { "TANK", "坦克" },
            { "MAGE", "法师" },
            { "ROGUE", "盗贼" },
            { "Ranged Shot", "远程射击" },
            { "Charged Shot", "蓄力射击" },
            { "Volley", "箭雨" },
            { "Drop", "丢弃" },
            { "Pick Up", "拾取" },
            { "Revive", "复活" },
            { "Magic Bolt", "魔法飞弹" },
            { "Healing Touch", "治疗之触" },
            { "Shiv", "匕首刺击" },
            { "Dashing Strike", "冲刺打击" },
            { "Sneak", "潜行" },
            { "Battle Hammer", "战锤" },
            { "Shield Aura", "护盾光环" },
            { "Tank Rush", "坦克冲锋" },
            { "Fire an arrow at a target.", "向目标射出一支箭。" },
            { "Fire an arrow at a target. Charge it up to increase speed, damage, and pierce.", "向目标射出一支箭。蓄力可提升箭矢速度、伤害与穿透力。" },
            { "Fire a stream of arrows at a target, hitting everyone in the area.", "向目标射出连串箭矢，命中范围内的所有敌人。" },
            { "Drop a held object", "丢下手持的物品" },
            { "Pick up an object to hold", "拾取物品并拿在手中" },
            { "Revive an ally if they have fallen", "复活倒下的队友" },
            { "Fire an unerring magic missile. Doesn't deal a lot of damage, but it always hits!", "发射一枚必定命中的魔法飞弹。伤害不高，但从不落空！" },
            { "Heal yourself or a nearby ally.", "治疗自己或附近的队友。" },
            { "A perfectly-aimed stab of the knife. Slow but deadly.", "精准的一记匕首突刺。速度较慢，但致命。" },
            { "Sprint to an enemy and attack them. You can't be damaged while dashing.", "冲向敌人并发起攻击。冲刺期间不会受到伤害。" },
            { "Become invisible to enemies (and other players). Ends when you perform an attack.", "对敌人（以及其他玩家）隐身。发动攻击时解除。" },
            { "A mighty swing of your trusty hammer.", "挥舞你信赖的战锤，奋力一击。" },
            { "Create a protective aura around yourself. Hold to increase damage reduction. At maximum charge, grants brief invulnerability.", "在自己周围生成保护光环。按住可提高伤害减免。蓄满后获得短暂无敌。" },
            { "Charge to a spot, knocking enemies out of the way while taking no damage.", "冲向指定位置，撞开沿途敌人且不受到伤害。" },
    };

    static string Norm(string s)
    {
        return Regex.Replace(s ?? string.Empty, @"\s+", " ").Trim();
    }

    static bool TryTranslate(string original, out string translated)
    {
        translated = null;
        if (string.IsNullOrEmpty(original))
        {
            return false;
        }
        if (k_Map.TryGetValue(original, out translated))
        {
            return true;
        }
        string norm = Norm(original);
        if (norm.Length == 0)
        {
            return false;
        }
        return k_Map.TryGetValue(norm, out translated);
    }

    [MenuItem("Boss Room/中文本地化/1-生成中文字体并设为回退字体")]
    public static void SetupChineseFont()
    {
        AssetDatabase.Refresh();

        var srcFont = AssetDatabase.LoadAssetAtPath<Font>(k_SourceFontPath);
        if (srcFont == null)
        {
            Debug.LogError("[中文本地化] 找不到源字体: " + k_SourceFontPath);
            return;
        }

        var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_FontAssetPath);
        if (fontAsset == null)
        {
            // 2048 图集 + 80 号采样：一页约可容纳 400+ 汉字，整批译文只需 1~2 页
            fontAsset = TMP_FontAsset.CreateFontAsset(srcFont, 80, 8, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (fontAsset == null)
            {
                Debug.LogError("[中文本地化] CreateFontAsset 返回 null，创建 TMP 字体资源失败");
                return;
            }
            fontAsset.name = k_FontName;
            AssetDatabase.CreateAsset(fontAsset, k_FontAssetPath);
            fontAsset.atlasTextures[0].name = k_FontName + " Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            fontAsset.material.name = k_FontName + " Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            AssetDatabase.SaveAssets();
            Debug.Log("[中文本地化] 已创建 TMP 字体资源: " + k_FontAssetPath);
            // 重新从磁盘加载，确保子资源（图集/材质）引用有效
            fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_FontAssetPath);
        }
        else
        {
            Debug.Log("[中文本地化] TMP 字体资源已存在，跳过创建");
        }

        if (fontAsset == null)
        {
            Debug.LogError("[中文本地化] 重新加载 TMP 字体资源失败: " + k_FontAssetPath);
            return;
        }
        // 触发 atlasTexture 属性初始化内部 m_AtlasTexture 字段，否则 TMP 3.0.6 动态扩页时会空引用
        var firstAtlas = fontAsset.atlasTexture;

        // 把所有译文中用到的字符预先写进动态图集，方便打包后无需运行时生成
        try
        {
            var sb = new StringBuilder();
            foreach (var kv in k_Map) sb.Append(kv.Value);
            foreach (var kv in k_GameData) sb.Append(kv.Value);
            string chars = new string(sb.ToString().Distinct().ToArray());
            string missing;
            bool ok = fontAsset.TryAddCharacters(chars, out missing);
            Debug.Log("[中文本地化] 预生成字形: 字符数=" + chars.Length + " ok=" + ok + (string.IsNullOrEmpty(missing) ? "" : (" 缺字=" + missing)));
            EditorUtility.SetDirty(fontAsset);
            for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
            {
                if (fontAsset.atlasTextures[i] != null)
                {
                    EditorUtility.SetDirty(fontAsset.atlasTextures[i]);
                }
            }
            AssetDatabase.SaveAssets();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[中文本地化] 预生成字形失败（不影响动态模式运行时生成）: " + e);
        }

        // 写入 TMP Settings 的通用回退字体列表
        var settings = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(k_TmpSettingsPath);
        if (settings == null)
        {
            Debug.LogError("[中文本地化] 找不到 TMP Settings: " + k_TmpSettingsPath);
            return;
        }
        var so = new SerializedObject(settings);
        var arr = so.FindProperty("m_fallbackFontAssets");
        if (arr == null || !arr.isArray)
        {
            Debug.LogError("[中文本地化] TMP Settings 中找不到 m_fallbackFontAssets");
            return;
        }
        bool exists = false;
        for (int i = 0; i < arr.arraySize; i++)
        {
            if (arr.GetArrayElementAtIndex(i).objectReferenceValue == fontAsset)
            {
                exists = true;
                break;
            }
        }
        if (!exists)
        {
            arr.arraySize++;
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = fontAsset;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("[中文本地化] 已把 " + k_FontName + " 加入 TMP Settings 全局回退字体");
        }
        else
        {
            Debug.Log("[中文本地化] " + k_FontName + " 已在 TMP Settings 回退字体列表中");
        }
    }

    static int LocalizeHierarchy(GameObject root)
    {
        int changed = 0;

        foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (tmp == null) continue;
            string zh;
            if (TryTranslate(tmp.text, out zh))
            {
                tmp.text = zh;
                PrefabUtility.RecordPrefabInstancePropertyModifications(tmp);
                EditorUtility.SetDirty(tmp);
                changed++;
            }
        }

        foreach (var legacy in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
        {
            if (legacy == null) continue;
            string zh;
            if (TryTranslate(legacy.text, out zh))
            {
                legacy.text = zh;
                PrefabUtility.RecordPrefabInstancePropertyModifications(legacy);
                EditorUtility.SetDirty(legacy);
                changed++;
            }
        }

        // 提示框文本 (UITooltipDetector.m_TooltipText)
        foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            if (mb.GetType().Name != "UITooltipDetector") continue;
            var so = new SerializedObject(mb);
            var p = so.FindProperty("m_TooltipText");
            if (p == null || p.propertyType != SerializedPropertyType.String) continue;
            string zh;
            if (TryTranslate(p.stringValue, out zh))
            {
                p.stringValue = zh;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mb);
                changed++;
            }
        }

        return changed;
    }

    [MenuItem("Boss Room/中文本地化/2-翻译预制体与场景文本")]
    public static void ApplyStaticText()
    {
        int prefabChanged = 0, prefabTotal = 0, prefabErrors = 0;
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        foreach (string guid in prefabGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
            prefabTotal++;
            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(path);
                int n = LocalizeHierarchy(contents);
                if (n > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    prefabChanged++;
                    Debug.Log("[中文本地化] 预制体 " + path + " 修改 " + n + " 处");
                }
            }
            catch (Exception e)
            {
                prefabErrors++;
                Debug.LogError("[中文本地化] 处理预制体失败 " + path + " : " + e.Message);
            }
            finally
            {
                if (contents != null)
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
            if (prefabTotal % 50 == 0)
            {
                Debug.Log("[中文本地化] 已处理预制体 " + prefabTotal + "/" + prefabGuids.Length);
            }
        }

        int sceneChanged = 0, sceneTotal = 0;
        string[] sceneFiles = Directory.GetFiles("Assets/Scenes", "*.unity", SearchOption.AllDirectories);
        foreach (string rawPath in sceneFiles)
        {
            string path = rawPath.Replace('\\', '/');
            var opened = SceneManager.GetSceneByPath(path);
            if (opened.IsValid() && opened.isLoaded)
            {
                Debug.Log("[中文本地化] 跳过编辑器中已打开的场景: " + path);
                continue;
            }
            sceneTotal++;
            try
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    n += LocalizeHierarchy(root);
                }
                if (n > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    sceneChanged++;
                    Debug.Log("[中文本地化] 场景 " + path + " 修改 " + n + " 处");
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[中文本地化] 处理场景失败 " + path + " : " + e.Message);
            }
        }

        Debug.Log("[中文本地化] 静态文本处理完成: 预制体 " + prefabChanged + "/" + prefabTotal + " 个有改动, 失败 " + prefabErrors + " 个; 场景 " + sceneChanged + "/" + sceneTotal + " 个有改动");
    }

    [MenuItem("Boss Room/中文本地化/3-翻译 GameData 职业与技能文本")]
    public static void LocalizeGameData()
    {
        int changed = 0, total = 0;
        string[] guids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/GameData" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var obj = AssetDatabase.LoadMainAssetAtPath(path);
            if (obj == null) continue;
            total++;
            try
            {
                var so = new SerializedObject(obj);
                bool dirty = false;
                string zh;

                // 角色资产的字段在顶层；技能资产的 Config 是嵌套对象，字段路径为 Config.DisplayedName / Config.Description
                string[] namePaths = { "DisplayedName", "Config.DisplayedName" };
                string[] descPaths = { "Description", "Config.Description" };
                foreach (string pth in namePaths)
                {
                    var dn = so.FindProperty(pth);
                    if (dn != null && dn.propertyType == SerializedPropertyType.String && k_GameData.TryGetValue(Norm(dn.stringValue), out zh) && dn.stringValue != zh)
                    {
                        dn.stringValue = zh;
                        dirty = true;
                    }
                }
                foreach (string pth in descPaths)
                {
                    var ds = so.FindProperty(pth);
                    if (ds != null && ds.propertyType == SerializedPropertyType.String && k_GameData.TryGetValue(Norm(ds.stringValue), out zh) && ds.stringValue != zh)
                    {
                        ds.stringValue = zh;
                        dirty = true;
                    }
                }

                if (dirty)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(obj);
                    changed++;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[中文本地化] 处理 GameData 失败 " + path + " : " + e.Message);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[中文本地化] GameData 处理完成: " + changed + "/" + total + " 个资产有改动");
    }

    // 批处理总入口（也可从菜单一键执行）：Unity.exe -batchmode -quit -executeMethod BossRoomChineseLocalization.RunAll
    [MenuItem("Boss Room/中文本地化/0-一键全部应用（字体+静态文本+GameData）")]
    public static void RunAll()
    {
        try
        {
            SetupChineseFont();
            ApplyStaticText();
            LocalizeGameData();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[中文本地化] RunAll 全部完成");
        }
        catch (Exception e)
        {
            Debug.LogError("[中文本地化] RunAll 失败: " + e);
            EditorApplication.Exit(1);
        }
    }
}
