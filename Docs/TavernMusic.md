# 酒館音樂

`BarScene` 的 `Bar Music` 使用 `FightSceneTest` 中的 `event:/Tavern`。來源為 `ProjectFMOD/FightSceneTest/Assets/Tavern.wav`。更新音樂後須重建 Desktop 的 Master 與 Master.strings，並在 Unity 刷新 FMOD Banks。

- 4/4 拍。第 1 至 24 小節為 114 BPM，第 25 至 32 小節為 113.8 BPM。第二個速度標記在 50.526316 秒，依錄音微調節拍，播放速度保持原速。
- 音檔在事件開始後 31 ms 進入，對齊錄音的起音。循環從事件起點到 67.397021 秒，共 128 拍，略過尾端額外的重音和靜音。原始 WAV 完整保留。
- 酒館動作沿用 `FmodBeatClock`。測試時確認第 25 小節速度切換、跨循環拍數連續、ESC 暫停及恢復。戰鬥和出征地圖沿用各自設定。

## 商業合作待辦

- [ ] 玩家自訂音樂匯入（待評估，尚未實作）。先評估本機匯入、自動偵測 BPM、首拍校準及試聽。商洽時可另討論與音樂人、廠牌合作推出附校拍資料的授權曲包，分開界定個人使用與公開分享範圍。
