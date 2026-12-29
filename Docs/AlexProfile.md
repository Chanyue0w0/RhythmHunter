# 戰士詳情 K-03

在 BarScene 開啟「出征與教學」，選擇哥布林洞穴，再選戰士的「角色詳情」。隊伍編排與加入／替換清單共用此頁。其他角色沿用原本的詳情。

用 A、D、左右鍵、方向搖桿或點選寶石切換預覽。按 ESC、返回鍵或手把 B 回到原按鈕。三顆預設為可預覽，正式戰鬥仍使用連斬譜。切譜不寫入存檔，不會替換戰鬥行為。

## Inspector

- 在非播放模式開啟 Assets/FightDemo/Resources/AlexProfile.prefab。以 1280 × 720 為基準，分組物件與各子物件都可使用 RectTransform 移動或縮放。文字沿用酒館的 Unity UI Text 與動態中文字型，進入遊戲時會套用字型和資料。
- CharacterDisplay 管理 Idle、齒輪、備註。根物件的 HeroProfilePanel 可調整 Idle Beats、Degrees Per Beat、Pulse 與譜石文字配色。齒輪和寶石以原始角度、縮放為動畫基準。
- Information、Call、Resonance、Fever、Footer 分別為資訊、啟奏、共鳴、爆發、底部按鍵。Resonance/GemSlots 可單獨調整三個按鈕及其圖層。
- Assets/FightDemo/Resources/AlexProfileData.asset 管理角色、待機圖、標題、詞條與文案。Stones 最多讀取前三筆。Not Developed 隱藏並向前遞補，Missing 只顯示空槽，Owned 可預覽。Equipped 是預設展示索引，正式版請保留 0。修改資料後重新開啟詳情。
- HP 與 Fever 需求取自角色。文案可使用 {hit}、{limit}、{beats}、{slash}、{extra}、{delay}，依序對應普通傷害、充能需求、持續拍數、強化傷害、追加傷害與延遲。接力、延奏與爆發的介紹文字屬資料設定。
- 素材位於 Assets/FightDemo/Arts/AlexProfile。角色本體仍引用原本 1.hero/idle 三幀，不需要複製。
