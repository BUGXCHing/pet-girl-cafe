# 棋室美术与新房间制作

## 从设定图到可拆的房间

1. 先确定角色、空间主题、固定镜头和交互物清单。墨雪的设定图在 `Assets/Muxue/Reference/Muxue-Original.jpg`。以观众视角核对，左眼是银白虹膜，有清楚的深色瞳孔。右眼是近黑虹膜，保留细小反光和可辨认的瞳孔。银短发、发侧黑白棋子和服装也应对照设定图。
2. 用设定图生成或绘制整张 16:9 构图参考。先把角色、家具和前后遮挡关系定下来，再细化每个可点物件。棋室把窗、灯、棋盒、壁炉、棋盘和座钟放在各自可辨认的位置，脸上的两只眼也留了足够的绘制空间。出图时给之后会动的火焰、钟针等留出可独立重绘的区域。
3. 锁定镜头、画幅、透视和坐标，用同一张图做两轮补画。一轮只拿掉人物、座钟和棋盘，补全桌面纹理及人物身后的地板和书柜。一轮拿掉桌椅、窗、壁炉与地上的棋子，补全墙面和棋盘格地板。生成式补画有几何和色调漂移时，只取目标缺口中的补画，沿原画透视线拼回，再逐处修边。
4. 从参考图分出完整物件。用单独的透明 PNG 保存窗、炉体、火焰、桌、棋盘、棋盒、灯、座钟、角色及散落棋子。物件被别的图层遮过的部分也要补齐，尤其是计划挪位置的家具。叠回原坐标后，单独隐藏每一层检查底下有没有原物残影、缺口、断线、重复阴影或描边色晕。

`art-source/Muxue-Go-Room.ora` 是已经对齐的 1672 × 941 分层示例，可用 Krita 或 GIMP 打开。图层名括号中是 Unity 对应的贴图名。默认显示睁眼构图；闭眼替换和火焰图层可单独切换。`art-source/` 也提供 `hero.png` 整图、`clean.png` 局部补画与 `empty.png` 空场补画。原制作提示词保存在 `Assets/Muxue/Reference/ArtPrompts.txt`。保留原画、补画和裁切位置的版本，导出的图层使用直通 Alpha 的 RGBA PNG。如果裁掉四周透明区域，同时记录裁切框 `[x, y, width, height]`，原点在整张画的左上角。

## 在 Unity 摆场景

打开 `Assets/Muxue/Scenes/GoRoom.unity`。在 Game 视图选择 16:9，使用正交相机。相机上的 `RoomFraming` 让整个 16 × 9 单位的画面可见。Scene 层级里的 `GoRoom` 预制体是补画底图，其余物件分别实例化。

- 将 PNG 放进 `Assets/Muxue/Art/`，用现有贴图作导入设置参照。选择 Sprite (2D and UI)、Single、Full Rect、中心 Pivot、100 Pixels Per Unit，开启 Alpha Is Transparency 和 Read/Write，保留 Alpha 通道。替换已有图时保留原有 `.meta`。检查当前 WebGL 导入设置也保留透明边缘。
- 以整张画的中心对应场景中心。在背景横跨 16、纵跨 9 个单位时，裁切框中心的世界坐标是 `((x + width/2)/W - 0.5) × 16`、`(0.5 - (y + height/2)/H) × 9`，其中 `W`、`H` 是源像素尺寸。用 SpriteRenderer 的实际大小对齐 `width/W × 16` 和 `height/H × 9`，保持子图层的相对位置。替换图层时先在共享机位叠图核对位置，再调整比例和透视。
- 用 Sorting Layer 和 Order in Layer 定前后。示例底图是 0、窗是 2、炉体是 4、桌是 18、桌灯是 20、棋盒是 22、棋盘是 24、角色是 26、座钟主体是 28。动态子层也要分配顺序，例如火焰在炉体上、眼睑在脸上，钟针和轴盖在钟盘上。复制预制体后留出排序间隔，避免同序重叠。
- 把静态物件和可交互物件分别保存成 `Assets/Muxue/Prefabs/` 下的预制体。交互物的根节点挂 `AmbientSound`，设置唯一 `Interaction Id`、两档音频和音量。该物件的主 SpriteRenderer 或其子 SpriteRenderer 负责命中。装饰只需要渲染组件。

### 光线、动作和可复用模块

棋室画面保留了插画的环境色。运行中的受光贴图使用 `Assets/Muxue/Materials/PaintedLight.shader`，在画面原有色彩上叠加 Unity 灯光。新增房间时先完成全部关档的校色，再依次检查窗、台灯和炉火的弱档、强档及叠加效果。

| 预制体 | 修改美术时要同步检查 |
| --- | --- |
| `Window` | `WindowRain` 向材质写入雨和闪电强度。窗框形状或贴图裁切变化时，调整 `PaintedLight.shader` 中 `RainPane` 的 UV 范围，让雨线与闪光留在玻璃内。 |
| `Lamp` | `DeskLamp` 在运行时创建点光源，并以灯罩位置驱动 `PaintedLight.shader` 中的局部压暗。换灯罩轮廓或尺寸后，校对点光源、灯罩锚点和桌面光斑范围。当前着色器读取一个全局灯位，同屏多盏独立台灯需要扩展这套绑定。 |
| `Hearth` | 炉体留出熄火时的炉膛。火焰有独立透明贴图、`FlameMotion.shader` 和 `HearthFlame`，脚本同时调节点光源。换炉体后检查火焰是否在炉膛内，熄火后是否完整恢复。 |
| `Clock` | 可复用 `LocalWallClock`。钟面、时针、分针、轴盖分别绘制，调整 `Dial Projection`、指针旋转中心及长度。用可辨认的本地时间核对两根针。 |
| `Bowls`、`GoBoard` | 静态外观配独立三档音频。搬到新房间时重新听声像和循环接点。 |
| `MuxueAwake` | 角色底图与局部眼睑、Animator 和声音组件可一起搬用。新坐姿或机位需要重画角色和眼帧。 |

### 角色眼睛和前景点击

`MuxueAwake.prefab` 的底图保持睁眼造型，`Eyelids` 子节点叠加 `Assets/Muxue/Art/MuxueLids/` 的 12 张局部眼帧。`Assets/Muxue/Animation/Drowsing.controller` 播放 `Drowsing.anim`。替换帧时保持全部 PNG 的画布尺寸、原点和肤色衔接，只画眼周必要的部分。逐帧前进检查眼皮轨迹，其他脸部和头部特征应保持固定。启动时核对闭眼，随后核对慢睁、慢闭和循环。整张 `MuxueSleeping.png` 可作为闭眼造型参考。

`Assets/Muxue/Scripts/RoomPointer.cs` 按 Sprite 网格、贴图 Alpha 和渲染顺序选中最上方像素。透明处让后面的物件收到点击。超过阈值的前景像素会挡住后面的物件，前景自身没有交互组件时，该处就不会触发。贴图未开启 Read/Write 时只能按网格遮挡。只给确实应穿透的特效或装饰子层挂 `RoomPointerIgnore`，例如眼睑覆盖层，避免对需要遮挡下方物件的实体前景使用。检查半透明边、轮廓缺口、重叠区和画幅以外。墨雪的 `girl` 是长按交互，首次开启及关闭后重开要求 `board` 和 `bowls` 都在发声，规则也在 `RoomPointer.cs` 中。

## 导出 Web 首屏

Web 模板用一张画面和一张像素命中图先接收普通道具点击，Unity 加载完后接管。资产在 `Assets/WebGLTemplates/Muxue/Entry/`，导出工具在 `tools/entry/`。美术、摆放或遮挡变化时，首屏资产和 Unity 场景需一起更新。先在 Unity 中构建并启动本地服务，再从仓库根目录运行以下命令。导出器等待 Unity 就绪后截取真实画布。

```sh
python tools/entry/export.py --url http://127.0.0.1:8000/
```

改摆放时，同时更新 `tools/entry/layout.json` 的物件与顺序，以及 `tools/entry/rects.json` 中以原图左上角为起点的像素裁切框。下列步骤也说明了调整模板和检查产物的方法。

1. 用 Unity 菜单 **Pet Girl Club → Build Web Player** 输出 WebGL 构建，在构建目录启动本地 HTTP 服务。例如在默认输出目录 `Builds/Web` 中运行 `python3 -m http.server 8000`。等待 Unity 画布接管，再截取同 16:9 机位、关档状态的画布生成 `room.webp`。
2. 逐个切换有视觉变化的物件到最高档，从相同画布坐标截出局部光效，边缘羽化后保存为独立 WebP。现有局部贴片是 `lamp.webp`、`hearth.webp` 和 `window.webp`，弱档由浏览器降低贴片不透明度。把各贴片的裁切框换成相对于画布的百分比，更新 `Assets/WebGLTemplates/Muxue/index.html` 的对应 `[data-light]` 定位和图片路径。
3. 用实际场景的裁切框、贴图 Alpha 和前后顺序生成 `hit.png`。从底往上写入单通道整数，背景、不可点的实心遮挡为 0，普通道具为 1 到 6，顺序是 `window`、`lamp`、`bowls`、`hearth`、`board`、`clock`。沿用约 12% 的 Alpha 门槛，只覆盖过门槛的像素；透明处保留后方编号。排除挂 `RoomPointerIgnore` 的纯效果层。缩小命中图时用最近邻采样，保存 PNG，以免产生新编号。首屏的角色遮挡写为 0，长按交互在 Unity 接管后进行。
4. 把资产写回模板并重新构建。以普通窗口、全屏和手机竖屏分别检查，切换前后的物件位置与命中区域应一致。加载过程中先点出一组声音和光效状态，等待 Unity 接管后逐项核对档位。

## 加道具和新房间要改的位置

**仅新增装饰**：把透明贴图和预制体放入场景，更新遮挡顺序。任何会盖住现有交互物的静态物件都要进入首屏命中图。重新导出首屏图与命中图。

**新增可点击道具**：先完成 Sprite、预制体和 `AmbientSound`，在 Unity Play 模式下验证。若它也应参与 Web 首屏、解锁后接管或声音链接，再同步修改下列位置：

| 位置 | 同步改动 |
| --- | --- |
| `tools/entry/` 与模板 `Entry/` | 注册裁切框、顺序和命中编号，更新三类产物。新增有视觉档位的道具时增加局部贴片。 |
| `Assets/WebGLTemplates/Muxue/room-entry.js` | 更新 `ids`、预设格式与命中编号映射。当前命中值从 1 起，转成数组下标时减 1。 |
| `Assets/Muxue/Scripts/RoomPointer.cs` | 更新 `RestoreListeningMix` 的 ID 顺序和长度校验。改动角色或联动道具时另查 `girl`、`board`、`bowls` 的特殊逻辑。 |
| `Assets/WebGLTemplates/Muxue/index.html` | 更新 `objectNames` 和页面文案。给新增光效补 `data-light` 标签和定位。 |
| `Assets/WebGLTemplates/Muxue/sleep-playback.js`、`listen.js` | 更新预设 ID、位数、全关预设，以及声音清单和默认音轨相关的固定引用。调整 ID 后重新导出 `RoomAudio/manifest.json` 与音轨。Web 构建会调用 `Assets/Muxue/Editor/RoomAudioExport.cs`。确认每个 ID 都有 `quiet` 和 `loud`。旧六位链接需要明确的兼容规则或迁移方案。 |

**新增房间**：复制 `GoRoom.unity` 为一个新场景，保留正交相机、`RoomFraming`、`RoomPointer` 和 AudioListener，从补画底图开始更换美术和摆放。当前 `Assets/Muxue/Editor/RoomBuild.cs` 把 `GoRoom.unity` 和 `PROJECT:Muxue` 写在构建参数里，`ProjectSettings/EditorBuildSettings.asset` 也只登记该场景。制作单独可打开的第二间房时，为它指定场景、对应的模板和输出目录。若两间房需要在同一个 Web 构建里切换，额外实现房间选择、场景加载以及首屏资源与预设按房间切换。模板的 `index.html`、`room-input.js` 通过名字 `Room Camera` 向相机发消息。改画幅时同时检查场景 `RoomFraming`、模板的比例样式、`room-fullscreen.js` 的横竖屏判断，以及首屏导出坐标和命中图。

## 交付前验收

- 在锁定机位叠回整张参考图。抽查移动或隐藏人物、灯、钟和桌以后露出的区域，再检查重叠处的接触阴影。
- 在 Unity Play 模式和实际 Web 构建中分别检查道具中心、轮廓、透明缺口和实体前景。用鼠标和触屏确认拖动不会当成一次点击。
- 逐个测试关、弱、强及叠加；检查窗口雨线、灯罩与光斑、炉内火焰、座钟指针和墨雪眼睛。全部关闭后画面应回到关档，声音应回到安静。
- 浏览器从冷加载进入，测试首屏点击、全屏旋转、Unity 接管、刷新后的分享预设，以及音量、声像和循环接点。原图层、Unity 画布和首屏贴片三处的位置应一致。
