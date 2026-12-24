using RhythmHunter.RhythmDemo;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace RhythmHunter.FightDemo
{
    public sealed partial class FightPauseController
    {
        RectTransform musicContent;
        Text musicStatus;
        readonly Text[] pulseOptions = new Text[4];
        bool musicPageOpen;
        FightCombatController musicFight;

        void BuildMusicPage(Transform parent, Font font)
        {
            musicFight = GetComponent<FightCombatController>();
            musicContent = FightMenuUi.Rect("MusicTesting", parent, Vector2.zero, new Vector2(1280,720)); Center(musicContent);
            void Label(string text, float y, int size, float height = 42)
            {
                var label = FightMenuUi.Label(musicContent, text, new Vector2(0,y), new Vector2(1160,height), font, size);
                Center(label.rectTransform);
            }
            void Button(string text, float x, float y, UnityEngine.Events.UnityAction action, float width = 320)
            {
                var button = FightMenuUi.Button(musicContent,text,new Vector2(x,y),new Vector2(width,50),font,action);
                Center((RectTransform)button.transform);
            }
            Label("戰鬥音樂・音律體感測試", 300, 30);
            Label(musicFight.Pulse switch
            {
                BattlePulse.Heavy => "重律｜金色拍前衛普攻加倍　A 戰鬥偶數拍　B 曲目強拍",
                BattlePulse.Swift => "疾律｜中衛每次成功呼叫，半拍後再呼叫一次",
                BattlePulse.Astral => "星律｜有效充能時，後衛共鳴充能",
                _ => "常律｜每拍行動，無額外加成"
            }, 246, 20);
            Button("原版", -405, 170, () => musicFight.MusicVersion = BattleMusicVersion.Original,250);
            Button("濾波漸進版", -135, 170, () => musicFight.MusicVersion = BattleMusicVersion.Filtered,250);
            Button("V2 分軌漸進版", 135, 170, () => musicFight.MusicVersion = BattleMusicVersion.LayeredV2,250);
            Button("V3 樂器解鎖版", 405, 170, () => musicFight.MusicVersion = BattleMusicVersion.LayeredV3,250);
            Button("自動：Combo / Fever", -360, 90, () => musicFight.MusicTesting = FightCombatController.MusicTestMode.Automatic);
            Button("手動階段", 0, 90, () => musicFight.MusicTesting = FightCombatController.MusicTestMode.ManualStage);
            Button("Fever 高潮試聽", 360, 90, () => musicFight.MusicTesting = FightCombatController.MusicTestMode.FeverPreview);
            Button("階段 −", -360, 10, () => { musicFight.ManualMusicStage--; musicFight.MusicTesting = FightCombatController.MusicTestMode.ManualStage; });
            Button("階段 ＋", 0, 10, () => { musicFight.ManualMusicStage++; musicFight.MusicTesting = FightCombatController.MusicTestMode.ManualStage; });
            Button("恢復播放並試聽", 360, 10, () => SetPaused(false));
            Button("音量 − 5%", -180, -70, () => musicFight.BattleMusicVolume -= .05f);
            Button("音量 ＋ 5%", 180, -70, () => musicFight.BattleMusicVolume += .05f);
            string[] transitionLabels = { "升階 − 0.5 拍", "升階 ＋ 0.5 拍", "降階 − 0.5 拍", "降階 ＋ 0.5 拍" };
            for (int i=0; i<4; i++)
            {
                int index=i;
                var button=FightMenuUi.Button(musicContent,transitionLabels[i],new Vector2((i-1.5f)*270,-140),new Vector2(240,44),font,() =>
                {
                    if (index<2) musicFight.MusicRiseBeats += index==0 ? -.5f : .5f;
                    else musicFight.MusicFallBeats += index==2 ? -.5f : .5f;
                });
                Center((RectTransform)button.transform);
            }
            for (int i = 0; i < pulseOptions.Length; i++)
            {
                int option = i;
                var b = FightMenuUi.Button(musicContent, "Pulse " + i, new Vector2((i-1.5f)*270,-198),
                    new Vector2(250,44),font,() =>
                    {
                        switch (option)
                        {
                            case 0:
                                if (musicFight.Pulse == BattlePulse.Swift) musicFight.SyncSwiftAttacks = !musicFight.SyncSwiftAttacks;
                                else musicFight.EnhancedHeavy = !musicFight.EnhancedHeavy;
                                break;
                            case 1: musicFight.SongAccents = !musicFight.SongAccents; break;
                            case 2: musicFight.HeavyLevel = (musicFight.HeavyLevel + 1) % 3; break;
                            case 3: musicFight.TracePulse = !musicFight.TracePulse; break;
                        }
                        musicFight.ClearPulseFeedback();
                        RefreshMusicPage();
                    });
                Center((RectTransform)b.transform);
                pulseOptions[i] = b.GetComponentInChildren<Text>();
            }
            musicStatus = FightMenuUi.Label(musicContent,"",new Vector2(0,-252),new Vector2(1160,60),font,16); Center(musicStatus.rectTransform);
            Button("返回暫停選單", -180, -303, () => ShowMusicPage(false));
            Button("恢復音樂預設", 180, -303, () => musicFight.ResetMusicTestSettings());
            Label("暫停時音樂與漸變凍結；恢復後生效　｜　ESC / B 返回", -344, 16);
            // Rows have different widths and button counts. Only link adjacent rows.
            var buttons = musicContent.GetComponentsInChildren<Button>();
            foreach (var source in buttons)
            {
                var origin = source.transform.localPosition;
                foreach (var direction in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                {
                    Button best = null;
                    float distance = float.PositiveInfinity, offset = float.PositiveInfinity;
                    foreach (var candidate in buttons)
                    {
                        Vector2 delta = candidate.transform.localPosition - origin;
                        float forward = Vector2.Dot(delta,direction);
                        if (forward <= 0 || (direction.x != 0 && delta.y != 0)) continue;
                        if (forward > distance || (forward == distance && Mathf.Abs(delta.x) >= offset)) continue;
                        best = candidate;
                        distance = forward;
                        offset = Mathf.Abs(delta.x);
                    }
                    if (best) navigation.Link(source,direction,best);
                }
            }
            musicContent.gameObject.SetActive(false);
        }

        public void ShowMusicPage(bool show)
        {
            musicPageOpen = show;
            navigation.InitialFocus = show ? null : musicButton;
            if (show && confirmSkip) RefreshBossActions();
            pauseContent.gameObject.SetActive(!show); musicContent.gameObject.SetActive(show);
            EventSystem.current?.SetSelectedGameObject(null);
            RefreshMusicPage();
        }

        void RefreshMusicPage()
        {
            if (!musicContent || !musicFight) return;
            musicContent.localScale = pauseContent.localScale;
            pulseOptions[0].text = musicFight.Pulse == BattlePulse.Swift
                ? (musicFight.SyncSwiftAttacks ? "疾律・對拍" : "疾律・原版")
                : musicFight.EnhancedHeavy ? "重律表演・強化" : "重律表演・原版";
            pulseOptions[1].text = musicFight.SongAccents ? "B 曲目強拍 ×2" : "A 偶數拍 ×2";
            pulseOptions[2].text = "表演強度・" + "低中高"[musicFight.HeavyLevel];
            pulseOptions[3].text = musicFight.TracePulse ? "時間檢測・開" : "時間檢測・關";
            if (musicFight.MusicVersion == BattleMusicVersion.Original)
            {
                musicStatus.text = $"原版完整編曲　｜　音量 {musicFight.BattleMusicVolume:P0}\n音樂漸進已暫停，Combo 與 Fever 不會改變編曲。";
                return;
            }
            string[] versions = { "原版", "濾波漸進版", "V2 分軌漸進版", "V3 樂器解鎖版" };
            string[] modes = { "自動 Combo / Fever", "手動階段 " + musicFight.ManualMusicStage, "Fever 高潮試聽" };
            musicStatus.text = $"版本：{versions[(int)musicFight.MusicVersion]}　｜　模式：{modes[(int)musicFight.MusicTesting]}\n" +
                $"音量：{musicFight.BattleMusicVolume:P0}　｜　強度：{musicFight.ComboMusicIntensity:P0}　｜　升 {musicFight.MusicRiseBeats:0.#} 拍 / 降 {musicFight.MusicFallBeats:0.#} 拍\n" +
                (!clock.LayeredMusicAvailable ? "分軌未載入，使用濾波備援；請檢查音樂銀行" :
                    musicFight.UsesRewardMusic ? $"本場解鎖 {musicFight.UnlockedMusicStage}/4｜" +
                        (musicFight.UnlockedMusicStage==4 ? "已全開；受傷不退階" : $"再成功 {musicFight.SuccessesUntilMusicUnlock} 次加入下一層") +
                        "｜降階拍數只用於試聽／Fever 退出" : "V2／濾波版仍依 Combo 升降；版本與音量會保存");
        }
    }
}
