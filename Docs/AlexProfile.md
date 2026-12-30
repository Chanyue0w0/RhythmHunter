# 初始六人角色詳情 · B 版

在酒館的「出征與教學」選擇哥布林洞穴，從隊伍編排或加入／替換清單進入角色詳情。清單每頁五人，武僧在第二頁。未指定新詳情的角色沿用原介面。

使用 A、D、左右鍵、方向搖桿或點選音能石切換預覽。使用 Esc、返回或手把 B 離開。選取只改變本次預覽，再次開啟回到預設石，不修改戰鬥和存檔。

## 共用版面

開啟 Assets/FightDemo/Resources/AlexProfile.prefab。根節點的 Data 與 Additional Profiles 依角色 Prefab 參照選取對應資料。介面基準為 1280 × 720，文字進入酒館後使用酒館字型。

- CharacterDisplay 下的 Portrait 是六人共用的腳底基準。各角色的 Portrait Size 與 Portrait Offset 在個別資料調整。Idle Beats 控制待機週期，Degrees Per Beat 控制齒輪速度。
- Information 依角色資料顯示愛心與 Fever 需求，每顆心代表 2 HP。Tag1 至 Tag3 可各自調整底色和字色。
- Call、Resonance、Fever 各自管理標題和內文。Heading 的 Horizontal Layout Group 依圖示寬度自動排列名稱和條件，使用 Spacing 調整間距。
- EnergyStones/GemSlots 管理三個選項。根節點 Pulse、Active Color 和 Inactive Color 控制選取跳動和文字色。
- Footer/NodeLegend 管理節點圖例。節點和音能石圖片位於 Assets/FightDemo/Arts/AlexProfile。

## 個別角色

在 Assets/FightDemo/Resources 編輯 AlexProfileData、MageProfileData、RangerProfileData、DwarfProfileData、AlchemistProfileData 或 MonkProfileData。修改後重開詳情。

- Stones 最多三筆。Not Developed 隱藏並向前遞補，Missing 顯示不可選取的空槽，Owned 可預覽。Equipped 從 0 起算，指定預設展示索引。
- Call Node 選 Single 顯示單方形，Consecutive 顯示紅色雙方形連線，Separated 顯示可跨拍的分離方形。Call Hint 是額外的節拍說明。
- Trigger 選 Automatic 顯示金色菱形，Call To Release 顯示金色雙框方形。Condition 說明前置條件，Description 說明效果。
- 石頭的 Tags、Call Title、Call Text、Fever Title、Fever Text 留空時沿用角色設定。戰士支援 {hit}、{limit}、{beats}、{slash}、{extra}、{delay}。
- 武僧的 12 點傷害與額外增傷加倍、精煉藥水解除負面狀態都是設計預覽。矮人工匠、煉金術師、武僧尚未定案的專屬 Fever 以破折號保留。
