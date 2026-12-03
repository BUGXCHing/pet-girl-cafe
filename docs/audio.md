# 墨雪棋室的声音制作实录

棋室有六个独立环境声模块，分别挂在窗户、壁炉、座钟、台灯、棋盒和棋盘上。每个物件按「关 → 小声 → 大声 → 关」循环。窗户的两档用不同的雨声，其余五个物件在同一录音上调音量。角色的两个档位是两条不同的 ASMR，使用独立的长按交互。

## 从 AI 筛选到人工听选和自录

1. **AI 初筛。** 按声音动作、质地和循环所需时长筛选素材，先检查来源和授权，再找雨势稳定、无突兀事件的片段，或接近桌面轻抚、手中拢动小物件的候选。为同类候选做编号试听，保留原链接、截取范围和处理方法。AI 可以评估波形、定位低能量片段和生成试听文件。
2. **人工选择。** 在相近响度下听候选，先听单轨，再与关联声源叠放。窗户选小雨 A3 和大雨 B2，棋盒选 Q4。棋盒保留两次拢动和中间停顿，给持续的雨声与轻抚留出空隙。将最终选择写进 Unity 素材来源和网页声音来源。
3. **作者自录。** 连续轻抚候选进入独立试听后，棋盘采用项目作者录制的语音备忘录《棋盘音效》。保留自然的轻抚节奏和换手间隔，用低能量的房间底噪衔接首尾。重做时先录一段连续动作，并在两端各留几秒相同的房间底噪，便于选剪点。

## 录音来源、剪点与声像

下表的增益是 Prefab 和 Web 清单中的线性系数。声像为 Prefab 的 `stereoPan`，负数偏左，正数偏右。环境成品循环时长以 Web WAV 为准。

| 元素与文件 | 来源和剪辑 | 循环 | 声像 | 小声增益 | 大声增益 |
| --- | --- | ---: | ---: | ---: | ---: |
| 窗户小雨 `RainLight.wav` | A3，原录音约 30:00–31:00，0.8 秒等功率交叠。[TSP-Talk](https://freesound.org/people/TSP-Talk/sounds/845519/) | 60 秒 | −0.55 | 0.132 | — |
| 窗户大雨 `RainHeavy.wav` | B2，原录音约 00:54–01:30，0.8 秒等功率交叠。[JW_Audio](https://freesound.org/people/JW_Audio/sounds/812182/) | 36 秒 | −0.55 | — | 0.305 |
| 壁炉 `HearthFire.wav` | F2，原录音约 00:49–01:11 的稳定燃烧段，0.8 秒交叠。[NomadApe](https://freesound.org/people/NomadApe/sounds/444920/) | 21 秒 | +0.58 | 0.24 | 0.66 |
| 座钟 `ClockTick.wav` | T2，保留 20 拍，在两拍间用 0.06 秒底噪交叠，检查接缝前后的滴答间隔。[ZoeVixen](https://freesound.org/people/ZoeVixen/sounds/417593/) | 20 秒 | +0.45 | 0.186 | 0.50 |
| 台灯 `DeskLampHum.wav` | L1，原录音约 00:02.32–00:10.47，按电流声相位搜索最佳尾点，再用 0.35 秒交叠。[keus92](https://freesound.org/people/keus92/sounds/502770/) | 7.794 秒 | −0.27 | 0.10 | 0.28 |
| 棋盒 `GoBowlPebbles.wav` | Q4，原录音 3.24–4.86 秒及 28.30–30.65 秒，保留两次动作和停顿。[Dalibor](https://freesound.org/people/Dalibor/sounds/34174/) | 5.65 秒 | −0.48 | 0.34 | 0.78 |
| 棋盘 `GoBoardStroke.wav` | 作者自录《棋盘音效》，取 00:00.82–00:35.75，用 0.26 秒房间底噪等功率交叠。 | 34.67 秒 | 0 | 0.15 | 0.42 |
| 角色 `MuxueASMR1.mp3` / `MuxueASMR2.mp3` | 两轨维持原录音左右声道，分别对应第 1 档和第 2 档。 | 约 15:11.76 / 14:19.82 | 原始双声道 | 0.67 | 0.67 |

环境声制作稿是带 `smpl` 循环区间的 16-bit PCM WAV。将尾端与开头交叠，再按原录音采样顺序跨回开头。稳定的嗡鸣先对齐相位，交叠时按相关性补偿能量。部分制作稿在循环区间前后各写入 4096 帧周期保护采样，`smpl` 的终点为包含式采样索引。Web 导出只取完整有效周期，以周期边界重采样为 24 kHz 双声道 PCM。验收时连听至少三轮，检查爆点、断拍、底噪抽动和重复动作是否抢耳，再对照波形的首尾采样差、两侧 50 ms RMS 和满幅采样。既有 [wave-seams.txt](measurements/wave-seams.txt) 记录棋盒有单个满幅采样，其余这些环境轨在该次检查中为零。

声像在编辑器里以干声烘焙。`RoomStereoBake.cs` 读取 `Editor/DryAudio`，`WaveStereoBalance.cs` 用 `sqrt(1−pan)` 与 `sqrt(1+pan)` 分别处理左右声道，在需要时按共同系数留出 PCM 峰值余量。运行时启用 `stereoPanBakedIntoClips` 的 `AudioSource` 保持居中，Web 也直接播放带声像的文件。角色的两条 MP3 在烘焙时保留原始声场。

ASMR1 从开头截至 911.76 秒，剪点落在约 0.64 秒的双声道自然停顿，停顿区 RMS 约 −69.9 dBFS。ASMR2 保留全段约 859.82 秒。两轨首端淡入 0.05 秒，末端淡出 0.15 秒，以 128 kbps MP3 保存。最终母带分别为 −27.4、−27.5 LUFS，真峰分别为 −8.5、−4.6 dBTP。保留原录音的轻重变化，试听时也检查 MP3 播放器实际跨尾回首的听感。

## 混音冲突与动态

[environment-levels.txt](measurements/environment-levels.txt) 测量单轨完整 WAV 和组合 60 秒的立体声循环 PCM，记录综合 LUFS、活跃 400 ms 窗的 P90 LUFS 与真峰 dBTP。滑窗步长 100 ms，活跃阈值为 −70 LUFS 与该段综合响度减 10 LU 两者中的较高者。组合同时检查同相位起播和独立随机起点，全六源每档 48 组，其他组合每组 12 次。结果对应环境六源，采用播放总线控峰前的 PCM。

- **窗户和棋盘。** 先听雨声是否盖过手在棋盘上的细摩擦。小雨和小棋盘的活跃 P90 分别为 −36.3、−36.2 LUFS，大雨和大棋盘为 −27.9、−27.3 LUFS。大雨综合响度比大棋盘高 1.8 LU，旧版相差 5.9 LU。另测窗户大声配其余小声、窗户小声配其余大声。
- **壁炉和台灯。** 连续嗡鸣和间歇木柴爆裂一起听，确认两者均可辨识。壁炉综合响度比台灯高约 4.4 LU（小声）或 4.2 LU（大声）。窗户、壁炉、台灯三源以及加入棋盘的四源组合均有记录。
- **全小声和全大声。** 试验版六源全小的随机组合最高 −7.7 dBTP。全大同相位为 −0.8 dBTP，48 个随机组合最高 −0.2 dBTP，旧版的随机最高值为 +0.2 dBTP。大声档的棋盒单轨 −2.1 dBTP，壁炉 −3.6 dBTP。单轨响度接近时，短促响动仍可能显得更近。
- **峰值压力和 Web 总线。** [mix-peaks.txt](measurements/mix-peaks.txt) 把同一声道、同一极性的六路峰值刻意对齐，试验版可到 +5.7 dBTP。Web 实现使用 4 倍过采样的 `WaveShaper` 软限幅，曲线在幅度 0.7 后进入软拐点，渐近上限 0.8。复测时分别记录限幅前压力和成品输出，设备重采样、响度和实际输出以对应平台实测为准。

## 角色的五秒门控

```mermaid
stateDiagram-v2
    state "关闭并重新上锁" as Locked
    state "ASMR 1" as First
    state "ASMR 2" as Second
    [*] --> Locked
    Locked --> First: 棋盘和棋盒都开启，且有效长按满 5 秒
    First --> Second: 再有效长按满 5 秒
    Second --> Locked: 再有效长按满 5 秒
```

`RoomPointer.cs` 的计时使用 `Time.realtimeSinceStartupAsDouble`，阈值为 5 秒。首次从关闭态启动时，按下前棋盘和棋盒就要处于非零档，并在这次按压期间连续保持开启。中途关掉又开，`OffRevision` 也会使本次按压失效。按压需要持续命中角色可见像素，且由同一个指针完成。移动超出短边 2.5% 的容差、拖离命中范围、多指打断、提前抬手或输入取消都会结束计时。满 5 秒时切档一次，继续按住也只切一次。播放后可独立关闭棋盘、棋盒，接下来切 ASMR2 或关闭均只需有效长按。关闭立即恢复门控，角色档位刷新后回到关闭。

[character-chrome.txt](measurements/character-chrome.txt)、[character-chrome-touch.txt](measurements/character-chrome-touch.txt) 和 [character-webkit.txt](measurements/character-webkit.txt) 覆盖鼠标、触控模拟及 WebKit。无门控、只有单个门控、短按、4.4 秒抬手和拖离再返回均未触发。有效长按在约 5.00–5.02 秒触发，测试也覆盖持续按住、关两门后独立切换、再上锁及刷新。长录音测试日志属于增益 0.35 的阶段构建，表中 0.67 以当前角色 Prefab 和已绑定 ASMR 的成品清单为准。

## 本地循环与替换

**Unity。** `AmbientSound.cs` 使用本地 2D `AudioSource` 循环，默认静音，普通同轨切档保留播放位置，两个不同文件切档时由两路声音淡入淡出。桌面 Unity 运行使用随工程或构建提供的本地音频。WebGL 的浏览器音频启用后，Unity 停止自己的音源以避免叠播。

**Web。** `RoomAudioExport.cs` 从 Prefab 生成同源 `RoomAudio/manifest.json`、声音文件和 `credits.html`。页面初次加载时由 `sleep-playback.js` 获取清单及素材，IndexedDB 以带文件内容版本号的 URL 缓存音频字节。环境 WAV 用 `AudioBufferSourceNode.loop` 在内存循环。长 MP3 转成自包含的 data URL，由设有 `loop` 的媒体元素走相同混音总线。素材装载完成后，播放、切档、叠放及跨尾回首可在零网络请求下运行。长录音测试在音频 HTTP 被阻止时也验证了缓存重用。冷启动需能取得页面和素材，设备锁屏、浏览器后台和系统音频会话需另在目标设备验收。

**贡献者替换顺序**

1. 选择可再分发的自录或第三方录音，记录作者、原链接、授权与改动。准备两到三条对照候选给人听，批准后再绑定。棋室原创部分按本仓库 CC BY 4.0 发布。表中的小雨、大雨、壁炉、座钟、台灯、棋盒共六段 Freesound 原录音为 CC0 1.0，保留各自来源。更新 `Assets/Muxue/Editor/AudioCredits.html` 与 `Assets/Muxue/Reference/素材来源.txt`。[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) · [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)
2. 环境声用 mono 或 stereo 的 16-bit PCM WAV，写入至少一个合法的正向 `smpl` 循环，保留干声到 `Assets/Muxue/Editor/DryAudio/`。让 `Assets/Muxue/Audio/` 里的对应播放文件名与干声一致。替换同名文件时保留其 `.meta` 引用，在对应 Prefab 的 `AmbientSound` 核对 `approvedClip`、`approvedLoudClip`、增益和声像。执行 Unity 菜单 `Pet Girl Club → Bake Stereo Balance`，再构建 WebGL 让导出器更新成品。只重导音频时可调用 `PetGirlClub.Editor.RoomAudioExport.ExportFromEnvironment`，通过 `MUXUE_WEB_OUTPUT` 指向已有 Web 构建目录。
3. 角色开源工程保留 `MuxueAwake` 的 `approvedClip`、`approvedLoudClip` 两个插槽，开源版默认将两个槽留空，开发者可自行绑定可再分发录音。原 ASMR 录音作者为 まひなちゃん（@mahina_asmr），项目方确认得到在「墨雪」中使用的许可。该项目专用许可与开源许可分别管理，线上版 MP3 留在获准的发布流程中，开源仓库和公共构建排除这两个文件及其内嵌、转码副本。替换时优先用有明确再分发许可的双声道音源，保留左右声道，分别验收两个插槽。[ASMR 1 原帖](https://x.com/mahina_asmr/status/2104788894571196918) · [ASMR 2 原帖](https://x.com/mahina_asmr/status/2117795434496409663)
4. 在 Unity 与浏览器重测单轨、混音、循环接缝和角色手势，确认公开 `RoomAudio/manifest.json` 只列已批准的可分发音轨。Web 先确认素材缓存就绪，再切断网络观察正在播的声音、切档以及轨尾回首。若复用已打开页面，重新载入以应用更新的清单与增益。
