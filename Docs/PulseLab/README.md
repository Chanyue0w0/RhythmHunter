# Ritual Slam 音律測試

以音樂拍 0 為起點。Astral 沿用原事件 121 BPM。Heavy 與 Swift 使用分段速度，原始音檔保留。每次循環 32 音樂拍。

|曲目|循環起點 (秒)|Boss 段起點 (秒)|起點拍數 → Boss 拍數|
|---|---:|---:|---|
|Astral|47.603|63.471|96 → 128|
|Heavy|58.742|74.352|120 → 152|
|Swift|46.729|62.241|96 → 128|

使用 Python、NumPy 及 FFmpeg，在專案根目錄執行 python Tools/Audio/pulse_audit.py 重建分析與試聽。timing.json 提供原檔雜湊、人工選定的分段拍數與秒數、BPM、相似段落比對及每四拍的局部起音偏移估計。偏移搜尋範圍 ±55 ms，受切分音與弱音影響，不能當作每一拍的準確度。星律為 FFmpeg 解碼參考，與 FMOD MP3 起始裁切可能不同。

click 是全曲對拍，loop 是連接三輪，transition 進入 Boss，ending 是曲末。這些是離線試聽，需另在 FMOD 驗證回呼及實機聽感。
