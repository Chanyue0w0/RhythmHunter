using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using RhythmHunter.FightDemo;
using Animator = RhythmHunter.FightDemo.FightCharacterCombatAnimator;

namespace RhythmHunter.FightDemoEditor
{
    // Drop a single database number in Temp/HeroImport.request while out of Play mode.
    [InitializeOnLoad]
    static class HeroExpansionImport
    {
        const string Request = "Temp/HeroImport.request", Result = "Temp/HeroImport.result";
        const string Root = "Assets/FightDemo/", Battle = Root + "Prefabs/ArtBattle/";
        struct Hero
        {
            public string id, folder, name, job, role, action, ability, intro;
            public int hp, power;
            public Hero(string id,string folder,string name,string job,string role,int hp,int power,string action,string ability,string intro)
            {
                this.id=id; this.folder=folder; this.name=name; this.job=job; this.role=role;
                this.hp=hp; this.power=power; this.action=action; this.ability=ability; this.intro=intro;
            }
        }
        static readonly Hero[] Heroes = {
            new("Minotaur","3.minotaur","牛頭人","震脈武僧","輸出",4,2,"震拳／崩山擊","震拳 2 傷，命中內勁＋1\n集滿 3 點再呼叫，崩山擊 10 傷","念珠一響，震脈武僧便將內勁匯入雙拳。滿勁可保留，前衛也能接受工匠的鍛造充能。"),
            new("Bard","7.bard","共鳴吟遊詩人","吟遊詩人","輔助",2,1,"疾風旋律／三重奏","全隊順風 8 拍\n兩名隊友皆呼叫後再演奏，造成 3 傷","精靈琴手以琴聲引來順風。兩名夥伴都接過旋律後，下一次撥弦就能奏出三重奏。"),
            new("Windblade","8.windblade","風鳴劍豪","劍豪","坦克",3,1,"架劍／反擊","架劍格擋，半拍後反擊 1 傷\n順風時無需擋中","劍豪聽見刀鋒上的風聲。順風時每次架劍都能拔刀反擊。"),
            new("Dancer","9.dancer","風弦戰舞者","戰舞者","輔助",2,1,"接力之舞","環刃 1 傷，隊友下次攻擊＋1\n順風時環刃 3 傷、接力＋2","舞者揮動雙環刃，讓隊友接住舞步。等待另一名隊友主動出擊時，接力才會消耗。"),
            new("Lancer","10.lancer","鳴槍聖騎士","聖槍騎士","輸出",4,2,"聖槍準備／聖槍反擊","準備 2 拍，格擋啟動 6 拍架勢\n隊友擋中時突刺 3 傷","聖槍在架勢中共鳴。待命或反擊時再次呼叫可普通突刺，保留現有架勢。"),
            new("Drummer","11.drummer","共振戰鼓勇士","戰鼓勇士","輔助",4,2,"激戰鼓聲／戰鼓共振","鼓擊 2 傷，三次激怒敵人\n憤怒 8 拍內改為 5 傷","獸人勇士以鼓聲激怒哥布林，結束後冷卻 4 拍。搭配擅長格擋與反擊的夥伴，把密集的攻勢化為優勢。"),
            new("Cleric","34.cleric","聖音祭司","祭司","輔助",3,0,"聖音祝福","祝福維持 4 拍\n下次格擋回復 1 HP","神聖鐘聲守護同伴。重複呼叫刷新祝福，成功格擋時消耗，滿血亦會消耗。"),
            new("Duelist","12.duelist","雙鳴劍客","雙劍士","輸出",3,2,"雙鳴斬／回應斬","斬擊 2 傷，間隔一次隊友呼叫\n再出手改為 5 傷","紅藍兩劍輪流回應同伴。只記錄成功的主動呼叫，空拍不影響接續。"),
            new("Echo","14.echo","回聲劍士","劍士","輸出",3,2,"回聲斬","斬擊 2 傷，下一拍呼叫隊友\n劍影自動追加 2 傷","劍匣記下斬擊的震動。隊友必須在緊接的下一拍出手才能喚醒劍影。"),
            new("Dragoon","15.dragoon","脈衝龍騎士","龍騎士","輸出",4,3,"脈衝躍升","起跳 2 拍後落地 6 傷\n提前呼叫立即落地 3 傷","脈衝靴推動龍槍升空。等待期間可以呼叫其他同伴，落地時瞄準首位敵人。"),
            new("Meteor","16.meteor","隕星魔導士","魔導士","輸出",2,5,"隕星預約","每次呼叫各預約一枚隕星\n3 拍後落下造成 5 傷","星盤記下每次預約的時刻。連續施法可以讓隕星逐拍落下，命中當下最前方的敵人。"),
            new("Chrono","30.chrono","發條時術師","時術師","輔助",3,0,"發條加速","上一位隊友的等待縮短 2 拍\n加速的隕星或躍升傷害＋2","每次只推進一項。懷錶加速躍升、最早一枚隕星、聖槍準備或藥水調製與精煉。沒有等待時不生效。")
        };
        static HeroExpansionImport() => EditorApplication.update += Tick;

        static void Tick()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || !File.Exists(Request)) return;
            try
            {
                string raw = File.ReadAllText(Request).Trim();
                File.Delete(Request);
                File.WriteAllText(Result, "RUNNING " + raw);
                int number = int.Parse(raw);
                int index = number == 6 ? 0 : Array.FindIndex(Heroes, h => h.folder.StartsWith(number + ".", StringComparison.Ordinal));
                if (index < 0) throw new ArgumentException("Unsupported hero " + number);
                Import(Heroes[index],number);
                File.WriteAllText(Result,"PASS " + number + " " + Heroes[index].id);
            }
            catch (Exception e) { File.WriteAllText(Result,"FAIL " + e); }
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new FileNotFoundException(path);
            return asset;
        }

        static Sprite[] Frames(Hero hero,string type,int count)
        {
            bool vfx = type == "vfx";
            var frames = new Sprite[count];
            for (int i=0; i<count; ++i)
            {
                var path = $"{Root}Arts/角色/{hero.folder}/{type}/{type}_{i+1}.png";
                if (!File.Exists(path)) throw new FileNotFoundException(path);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                bool monkIdle = hero.id == "Minotaur" && type == "idle";
                // Match warrior pixel pitch (100 PPU / 0.627 scale). Feet center at (248, 0).
                importer.spritePixelsPerUnit = monkIdle ? 160 : vfx ? 32 : 24;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = monkIdle ? new Vector2(248f / 536f, 0) : new Vector2(.5f,vfx ? .5f : .125f);
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                frames[i] = Load<Sprite>(path);
            }
            return frames;
        }

        static Animator.Sequence Action(Animator.CombatAnimation kind,Sprite[] frames)
        {
            var sequence = new Animator.Sequence();
            sequence.Configure(kind,frames,8,-1,-1,-1);
            sequence.ConfigureFrameBeats(new[] {.15f,.23f,.22f,.4f});
            return sequence;
        }

        static void EditPrefab(string path,string template,Action<GameObject> configure)
        {
            if (!File.Exists(path) && !AssetDatabase.CopyAsset(template,path)) throw new IOException("Cannot copy " + template);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                root.name = Path.GetFileNameWithoutExtension(path);
                configure(root);
                PrefabUtility.SaveAsPrefabAsset(root,path,out bool success);
                if (!success) throw new IOException(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        static void Import(Hero hero,int number)
        {
            int behavior = (int)(number == 6 ? FightCharacterDefinition.AbilityBehavior.ResonanceMonk :
                number == 7 ? FightCharacterDefinition.AbilityBehavior.ResonanceBard :
                Enum.Parse<FightCharacterDefinition.AbilityBehavior>(hero.id));
            if (!Enum.IsDefined(typeof(FightCharacterDefinition.AbilityBehavior),behavior))
                throw new InvalidOperationException("Missing AbilityBehavior " + behavior);
            var guide = Load<FightHeroGuide>(Root+"Resources/FightHeroGuide.asset");
            var catalog = Load<BarHubCatalog>(Root+"Resources/BarHubCatalog.asset");
            if (catalog.guide != guide) throw new InvalidOperationException("Hero guide mismatch");
            var badge = Array.Find(guide.heroes,h=>h.role==hero.role && h.roleIcon);
            if (badge==null) throw new InvalidOperationException("Role " + hero.role);
            var idle=Frames(hero,"idle",3);
            bool monk = hero.id == "Minotaur";
            var attack=monk ? new[] {idle[2], idle[0], idle[1], idle[0]} : Frames(hero,"attack",4);
            var skill=monk ? new[] {idle[2], idle[0], idle[2], idle[1]} : Frames(hero,"skill",4);
            var effects=Frames(hero,"vfx",4);
            string visual = Battle+"VisualPrefab/"+hero.id+"_Visual.prefab";
            EditPrefab(visual,Battle+"VisualPrefab/Dwarf_Visual.prefab",root=>
            {
                var animator = root.GetComponentInChildren<Animator>(true);
                var renderer = animator.GetComponent<SpriteRenderer>();
                renderer.transform.localPosition = new Vector3(0,0,-.2f);
                renderer.transform.localScale = Vector3.one;
                animator.ConfigureIdle(null,renderer,idle,1,true);
                var normal = Action(Animator.CombatAnimation.NormalAttack, attack);
                var heavy = Action(Animator.CombatAnimation.HeavyAttack, skill);
                if (monk)
                {
                    normal.ConfigureFrameBeats(new[] {.10f,.15f,.10f,.15f});
                    heavy.ConfigureFrameBeats(new[] {.12f,.23f,.12f,.18f});
                }
                animator.Configure(renderer,new[]{ normal, heavy });
                var serial = new SerializedObject(animator);
                serial.FindProperty("useIdleFrameBeatDurations").boolValue=true;
                var beats=serial.FindProperty("idleFrameBeatDurations");
                beats.arraySize=3;
                for(int i=0;i<3;i++) beats.GetArrayElementAtIndex(i).floatValue=.25f;
                serial.ApplyModifiedPropertiesWithoutUndo();
                renderer.sprite=idle[0];
            });
            string path = Battle+hero.id+".prefab";
            var model = Load<GameObject>(visual);
            EditPrefab(path,Battle+"Dwarf.prefab",root=>
            {
                var animator = root.GetComponentInChildren<Animator>(true);
                if (!animator) throw new InvalidOperationException("Missing visual component");
                var old = PrefabUtility.GetNearestPrefabInstanceRoot(animator.gameObject);
                if (!old || old == root) throw new InvalidOperationException("Expected nested visual");
                if (PrefabUtility.GetCorrespondingObjectFromSource(old) != model)
                {
                    UnityEngine.Object.DestroyImmediate(old);
                    old = (GameObject)PrefabUtility.InstantiatePrefab(model,root.transform);
                    old.transform.SetAsFirstSibling();
                }
                old.name = model.name;
                root.transform.Find("HeadAnchor").localPosition = new Vector3(0,monk ? 2.4f : 1.5f,-.2f);
                root.transform.Find("FootAnchor").localPosition = new Vector3(0,0,-.2f);
                var serial = new SerializedObject(root.GetComponent<FightCharacterDefinition>());
                serial.FindProperty("characterId").stringValue=hero.id;
                serial.FindProperty("displayName").stringValue=hero.name;
                serial.FindProperty("role").intValue=(int)(hero.role=="輸出" ? FightUnitSlot.UnitRole.Damage :
                    hero.role=="坦克" ? FightUnitSlot.UnitRole.Tank : FightUnitSlot.UnitRole.Support);
                serial.FindProperty("maxHp").floatValue=hero.hp;
                serial.FindProperty("basicAbilityName").stringValue=hero.action;
                serial.FindProperty("normalAbilityBehavior").intValue=behavior;
                serial.FindProperty("normalAbilityPower").floatValue=hero.power;
                serial.FindProperty("forgeIcon").objectReferenceValue=null;
                var sprites=serial.FindProperty("expansionEffects");
                sprites.arraySize=effects.Length;
                for(int i=0;i<effects.Length;i++) sprites.GetArrayElementAtIndex(i).objectReferenceValue=effects[i];
                serial.ApplyModifiedPropertiesWithoutUndo();
            });
            var definition=Load<GameObject>(path).GetComponent<FightCharacterDefinition>();
            var member=Array.Find(catalog.heroes,h=>h.prefab==definition);
            int index=member?.guideIndex ?? Array.FindIndex(guide.heroes,e=>e.characterName==hero.name);
            if(index<0){ index=guide.heroes.Length; Array.Resize(ref guide.heroes,index+1); }
            guide.heroes[index]=new FightHeroGuide.Entry { portrait=idle[0], characterName=hero.name, profession=hero.job,
                role=hero.role, roleColor=badge.roleColor, roleIcon=badge.roleIcon, abilities=hero.ability };
            if(number==7)
            {
                var billy=Array.Find(guide.heroes,h=>h.characterName=="死亡比利");
                if(billy!=null && !billy.abilities.Contains("順風")) billy.abilities+="\n順風追擊後半拍追加 1 傷";
            }
            if(member==null)
            {
                member=new BarHubCatalog.Hero { prefab=definition, guideIndex=index, idle=Array.Empty<Sprite>() };
                Array.Resize(ref catalog.heroes,catalog.heroes.Length+1);
                catalog.heroes[catalog.heroes.Length-1]=member;
            }
            member.introduction=hero.intro;
            EditorUtility.SetDirty(guide);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(guide);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }
    }
}
