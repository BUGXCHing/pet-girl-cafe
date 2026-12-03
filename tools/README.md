# 开发工具

在仓库根目录创建 Python 环境。入口图导出需要 Pillow 和 Playwright，音量测量需要 NumPy 和系统的 FFmpeg。

```sh
python3 -m venv .venv
. .venv/bin/activate
python -m pip install Pillow playwright numpy
python -m playwright install chromium
ffmpeg -version
```

## 重做 WebGL 入口图

先构建 WebGL 并通过 HTTP 启动。以默认输出目录为例：

```sh
python3 -m http.server 8000 --directory Builds/Web
```

另开终端，在仓库根目录激活同一个 Python 环境，再运行：

```sh
python tools/entry/export.py --url http://localhost:8000/
```

已安装 Google Chrome 时，也可加 `--channel chrome` 使用它。脚本等待 Unity 引擎就绪且两层加载界面都隐藏，再截取实景画面及台灯、壁炉、窗户的亮态局部。它用 `entry/layout.json` 的层序和 `entry/rects.json` 中的像素矩形合成可点击区域。输出为 `Assets/WebGLTemplates/Muxue/Entry/` 下的 `room.webp`、`lamp.webp`、`hearth.webp`、`window.webp` 和 `hit.png`。已有 Unity `.meta` 与 GUID 会保留。更改亮态裁剪区域后，把脚本打印的百分比同步到模板 `index.html` 对应的 `[data-light]` 样式。重新构建 WebGL 后，更新的入口图才会进入构建。

## 测量环境音

```sh
python tools/audio/measure.py --web-root Builds/Web
```

将 FFmpeg 安装到 `PATH` 后运行。脚本读取 `RoomAudio/manifest.json` 中六种环境元素各两档的音源和增益，再调用 FFmpeg 的 `ebur128` 滤镜。终端报告分别给出单轨和 60 秒循环混音的积分响度（LUFS）、活跃窗口 P90 瞬时响度（LUFS）和真峰值（dBTP），最后列出六轨同极性峰值对齐的压力结果。可加 `--phases 0` 仅测零偏移和峰值对齐。自录 ASMR 轨道不参与计量。
