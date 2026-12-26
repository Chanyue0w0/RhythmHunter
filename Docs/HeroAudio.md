# 新角色戰鬥音效

本機開啟 output/HeroSFX/index.html 即可試聽 29 個動作。預設單音音量對應角色程式呼叫值，勾選原檔音量可單獨聽素材。HeroCombos.wav 是 18 秒的合成示範，不含歌曲和遊戲總音量處理。HeroLevels.wav 每秒播放一項，對照 Events.txt。

## 美術與音效交接

- 使用 REAPER 開啟 output/HeroSFX/HeroFX.rpp，保留相鄰的 Layers 目錄。依標記每秒一個事件。Body 是起音和主體，Texture 是摩擦與氣流，Resonance 是共鳴和餘音。
- 修改前另存工程，匯出個別音效時保留起音位置，使用 48 kHz 立體聲 WAV。替換 ProjectFMOD/FightSceneTest/Assets/SoundEffects 中的同名檔案，在 FightSceneTest.fspro 重新建置 Desktop，讓 Unity 更新 StreamingAssets。不要替換遊戲歌曲。
- 戰鬥播放使用 event:/SoundEffects/InCombat/。音量在 FightCombatController.Expansion.cs 與 FightCombatController.Aimed.cs 設定。調整時同步更新試聽工具的 gain 陣列。
- 若從原始碼重建，先備份手動修改的同名音檔、分軌、工程與事件。從專案根目錄依序執行 node Tools/Audio/hero_sfx.cjs 和 node Tools/Audio/hero_sfx_preview.cjs。前者會重新寫入音效、FMOD 事件資料及本機 REAPER 工程，後者僅產生試聽頁與音量示範。建置 FMOD 音效庫需另行執行。

## 測試

以 FMOD Studio 的 Master 與 Master.strings 音效庫逐項建立事件實例，離線錄音確認有 29 次起音。Unity 另測共鳴吟遊詩人、戰鼓勇士和發條時術師。戰鼓會避讓原本的敵方攻擊。比較傷害時需對齊第一個輸入的全局拍數，並核對實際格擋次數。
