# 一次点击怎样从首屏交给 Unity

线上版和开源版都能用普通静态文件服务器运行。首次访问时有两件耗时不同的事需要完成：玩家眼前的房间要尽早可点，Unity 的程序、完整场景和音轨则需要更长时间下载。实现位于 [Web 模板](../Assets/WebGLTemplates/Muxue/index.html)。

## 从进入页面到播放声音

1. HTML 优先请求 `Entry/room.webp` 和 `Entry/hit.png`。前者是从实际 Unity 房间截取的初始画面，后者按同一机位和遮挡顺序给可点击像素编号。两张图合计约 104 KB。解码完成后，页面开放点击，全屏按钮也随之可用。
2. [room-entry.js](../Assets/WebGLTemplates/Muxue/room-entry.js) 把指针位置归一化，读取命中图像素，直到在同一物件上松手才切档。它用局部贴图改变台灯、窗和壁炉的外观，同时发送 `muxue-level` 事件。比如台灯的事件带有 `id: "lamp"` 和 `level: 1`。快速入口保留六个公开物件的状态，角色长按由完整场景接管后生效。
3. [sleep-playback.js](../Assets/WebGLTemplates/Muxue/sleep-playback.js) 读取 `RoomAudio/manifest.json`。清单把每件物体的档位映射到文件和增益。玩家当前选择的音轨优先下载；Web Audio 在用户手势中解锁，音轨就绪后进入混音。短循环使用解码后的音频缓冲区，长角色录音按需创建本地媒体播放节点。缓存键含内容修订号。开源默认清单包含六件道具、七条 WAV；窗的两档使用独立录音。
4. 首屏显示之后，Unity 在后台启动。交接时网页把六位档位串交给 `RoomPointer.RestoreListeningMix`。例如 `100010` 代表窗和棋盘处于轻档，位序固定为窗、灯、棋盒、壁炉、棋盘、钟。同步期间抑制中间档位事件，使正在发声的音源继续播放。完成后由 [room-input.js](../Assets/WebGLTemplates/Muxue/room-input.js) 和 [RoomPointer.cs](../Assets/Muxue/Scripts/RoomPointer.cs) 接收手势，场景开始播放完整的眼睑、雨滴、火光和钟针效果。
5. 未选择的音轨会在后台依次存入 IndexedDB。已有音轨就绪的当前页面可以断网继续混音。离线重新打开整个网站还涉及页面和 Unity 文件的缓存。后台或锁屏还取决于操作系统是否保持浏览器音频会话。做移动端验收时，请分别测已打开页面断网、切后台和真机锁屏。

## 为什么改成这样

最初 Unity 下载和九轨音频预取同时开始，加载遮罩一直保留到引擎可用。我们先把完整的本地音频循环做通，解决反复传输长音频和循环接缝，再把首屏与引擎启动解耦。如今最先出现的房间可以真实改变声音档位。等候录音下载时，道具先给出视觉反馈。

手机全屏由 [room-fullscreen.js](../Assets/WebGLTemplates/Muxue/room-fullscreen.js) 管理。浏览器支持时请求系统全屏，否则在可用视口内横向显示。画面按 16:9 完整容纳，多余区域留黑，并考虑安全区。竖屏时，显示层顺时针旋转，点击坐标使用逆变换。退出全屏、真实转动手机、持续长按期间切后台都是重要的回归场景。

## 构建与换房间时检查什么

`RoomBuild.BuildWeb` 指定场景和 Web 模板。[RoomAudioExport.cs](../Assets/Muxue/Editor/RoomAudioExport.cs) 遍历预制体生成清单，复制长 MP3 并输出短 PCM 循环和署名页；Web 场景构建时会清掉已由网页单独读取的角色 MP3 引用，编辑器中的预制体仍保留绑定。新房间应给自己的输出目录和资源版本，以免把旧房间的首屏、坐标或音频清单混入新版。

改贴图位置后须同时更新入口命中图和局部亮态贴图。若修改物件 ID、六位状态编码、声音清单结构或导出路径，检查完整 Unity、快速入口和网页播放器三处。两个视图都要在横竖屏下试点，并专门在切换 Unity 的瞬间检查已开的声音是否连续。
