# Ritual Slam 音律測試

以音樂拍 0 為起點。Astral 沿用原事件 121 BPM。Heavy 與 Swift 使用分段速度，原始音檔保留。每次循環 32 音樂拍。

|曲目|循環起點 (秒)|Boss 段起點 (秒)|起點拍數 → Boss 拍數|
|---|---:|---:|---|
|Astral|47.603|63.471|96 → 128|
|Heavy|58.742|74.352|120 → 152|
|Swift|46.729|62.241|96 → 128|

使用 Python、NumPy 及 FFmpeg，在專案根目錄執行 python Tools/Audio/pulse_audit.py 重建分析與試聽。timing.json 提供原檔雜湊、人工選定的分段拍數與秒數、BPM、相似段落比對及每四拍的局部起音偏移估計。偏移搜尋範圍 ±55 ms，受切分音與弱音影響，不能當作每一拍的準確度。星律為 FFmpeg 解碼參考，與 FMOD MP3 起始裁切可能不同。

click 是全曲對拍，loop 是連接三輪，transition 進入 Boss，ending 是曲末。這些是離線試聽，需另在 FMOD 驗證回呼及實機聽感。

## Unity 內測試

- 單曲檢查用 Assets/RhythmDemo/Scenes/PulseMusicLab.unity，保留在 Editor，沒有加入發行場景。Play 後 F1 / F2 / F3 選星律、重律、疾律，選同一首可重播。P 暫停，C 節拍聲，L 循環，B 跳至 Boss。空白鍵或手把南鍵測量音樂拍。這裡三首都標示每一音樂拍，可用來分辨錄音的偏移和戰鬥頻率。
- 戰鬥用 Art2_FightScene 的 ESC 關卡選擇，選「音律測試」，前三關是相同的 NG → KNG → HNG，後三關是哥布林王。選好後載入關卡。若要測反擊，先載入對應音律的首領戰，再用「直達反擊前 4 拍」。也能在 FightLevelPlanner 指定 PulseTests 與索引 0 至 5。測試章節排除出征池、教學與下一關進度。
- 星律後衛領導，每拍行動。重律前衛領導，每兩拍行動一次，音樂保持原速。疾律中衛領導，每拍行動。FightCombatController.SwiftEffectTick 的偶數與奇數分別對應一般戰鬥拍及後續半拍，只供明確指定的效果訂閱。它不會自動增加攻擊、毒傷或 Fever。領導位只顯示設計資訊，尚未賦予能力。
- 重律與疾律的 Boss 譜面分別取用 PulseHeavyChart、PulseSwiftChart。以原始譜面路線為基礎，重律只安排雙拍重音，疾律的常規格擋維持每拍最多一個。三段長按依序從前、中、後衛開始，最多兩鍵同時。反擊以四分之一戰鬥拍計算，最後一段延續至 Boss_End。星律使用原始譜面。
- 改歌時先重測、更新 FMOD 事件與 PulseTrack 的時間點、建置 Master Bank，再核對遊戲內拍點。固定 BPM 的曲長換算不適用於這兩首新歌。

## 重跑驗證

1. 在 Windows 專案根目錄用 64 位元 Python 執行 python Tools/Audio/pulse_bank_test.py。透過專案內 FMOD DLL 無聲播放，檢查兩輪原生循環、解除循環、每一拍的時間、暫停恢復與跳轉。Boss_End 後的混音尾音不列入拍數。
2. Unity 儲存場景後，從 Rhythm Hunter → Diagnostics → Pulse battles 各自執行 Normal turns、Counter holds、Early clear、Overtime clear。每個測試跑三首，結果寫入 Temp/PulseVerify.log。過程中請讓手把與鍵盤保持閒置。後兩項會在 Play Mode 當次物件暫停零血結束並以三倍速檢查轉場。
3. Windows Development Build 可加 --pulse-check 參數，在打包後自動輪流載入六個測試關卡並檢查事件、Marker、Boss 譜面參照。搜尋 Player.log 的 [Pulse] 結果。一般啟動不會觸發。

需要單獨建置這個 Windows 內測版時，在開啟專案的 Unity 編輯器閒置時建立 Temp/PulseBuild.request。它只會建置 BarScene 與 Art2_FightScene，輸出到 Builds/PulseQA，會覆蓋該目錄的上次測試版。結果寫入 Temp/PulseBuild.result。
