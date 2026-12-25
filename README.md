# VR 骑行 / VR Cycling

在 Unity 里骑行的 VR 项目：踩动功率车，画面按实车速度前进。没有设备时，也可以用键盘在电脑上骑。

A VR cycling project built in Unity. Pedal a smart bike and the scene moves at the bike's real speed. With no hardware, ride with the keyboard on a desktop.

![选景页 / Route menu](docs/images/01-routes-menu.jpg)

## 功能 / Features

- **五条环线 / Five looping routes**：在 VR 或电脑上骑行，共 14.2 km / Ride in VR or on a desktop, 14.2 km in total
- **实时数据 / Live data**：速度、踏频和功率来自功率车，心率来自心率带 / Speed, cadence and power from the bike, heart rate from a strap
- **第一人称骑行 / First-person riding**：画面里有车把和双手，随转向一起动 / Handlebar and hands in view, moving with the steering
- **AI 陪骑 / AI companions**：陪你一起骑，可以语音或文字对话，默认使用本地模型 / They ride with you and talk by voice or text, on local models by default
- **电脑模拟 / Desktop simulation**：不接设备也能骑，速度和心率为模拟数值 / Ride with no devices, using simulated speed and heart rate

## 五条路线 / Five routes

| | |
|---|---|
| ![灯塔海岸](docs/images/02-lighthouse-coast.jpg) **灯塔海岸 / Lighthouse Coast** · 2.86 km | ![晨雾森林](docs/images/03-mistwood-trail.jpg) **晨雾森林 / Mistwood Trail** · 2.23 km |
| ![雪岭公路](docs/images/04-alpine-pass.jpg) **雪岭公路 / Alpine Pass** · 3.41 km | ![红岩峡谷](docs/images/05-red-rock-valley.jpg) **红岩峡谷 / Red Rock Valley** · 3.01 km |
| ![蓝湾夜桥](docs/images/06-harbour-lights.jpg) **蓝湾夜桥 / Harbour Lights** · 2.71 km | 每条路线首尾相接，可以一直骑下去。<br>Every route is a closed loop, so you can keep riding. |

以上游戏画面来自电脑模拟模式。

The in-game pictures come from desktop simulation.

## 设备 / Devices

| 设备 / Device | 用途 / Used for | 连接方式 / Connection |
|---|---|---|
| Wattbike 功率车 / Wattbike smart bike | 速度、踏频、功率 / Speed, cadence, power | 蓝牙 FTMS，经 Python 服务传到 Unity / Bluetooth FTMS, passed to Unity by a Python service |
| Polar H10 心率带 / Polar H10 heart-rate strap | 心率 / Heart rate | 蓝牙 / Bluetooth |
| VR 头显和手柄 / VR headset and controllers | 观看和菜单操作 / Viewing and menus | OpenXR |
| Windows 电脑 / Windows PC | 运行 Unity 和本地 AI / Runs Unity and the local AI | |

## 演变过程 / How it evolved

| 早期版本 / Early version | AI 陪骑 / AI companions | 现在的版本 / Current version |
|---|---|---|
| ![早期版本](docs/images/07-early-version.jpg) | ![AI 陪骑](docs/images/08-ai-companions.jpg) | ![现在的版本](docs/images/02-lighthouse-coast.jpg) |
| 一条测试赛道，接入实车和心率数据<br>One test track with live bike and heart-rate data | 陪你一起骑，途中可以对话<br>They ride with you, and you can talk on the way | 五条完整路线<br>Five full routes |

## 操作 / Controls

| 按键 / Key | 作用 / Action |
|---|---|
| `1`–`5`、`←` `→` | 选择路线 / Choose a route |
| `Enter` | 电脑模拟 / Desktop simulation |
| `V` | VR 自行车 / VR bike |
| `↑` `↓` `←` `→` | 加速、刹车、转向 / Accelerate, brake, steer |
| `B`、`H` | 连接功率车、心率带 / Connect the bike, connect the heart-rate strap |
| `Tab` | 显示或隐藏仪表 / Show or hide the display |
| `Esc` | 返回选景页 / Back to the menu |

## 仓库内容 / What is in this repository

| 文件夹 / Folder | 内容 / Contents |
|---|---|
| `Assets/vrcycling/Scripts/Rides` | 路线、布景、灯光、骑行和界面代码 / Routes, scenery, lighting, riding and interface code |
| `Assets/vrcycling/Scripts/Devices` | 功率车和心率带的连接代码 / Bike and heart-rate strap connection code |
| `Assets/Resources` | 着色器、天空、地表和建筑贴图 / Shaders, skies, ground and building textures |
| `Tools/OfflineAI`、`Tools/Ollama` | 本地语音和对话服务 / Local speech and chat services |
| `Tools/Rider` | 生成车把和双手模型的脚本 / Scripts that build the handlebar and hands |

这里公开的是功能代码和素材，**不包含 Unity 主场景、部分内部模块和不能再分发的第三方模型，所以不能直接打开运行**。使用的版本是 Unity 2022.3.62f2。

This repository shares the feature code and assets. **It leaves out the main Unity scene, some internal modules and third-party models that cannot be redistributed, so it will not run as it is.** The project uses Unity 2022.3.62f2.

`Assets/vrcycling/Scripts/Devices/websocket.py` 可以单独运行，需要 Python 包 `websockets` 和 `bleak`。脚本按设备名查找，换成其他品牌时请修改开头的名字。

`Assets/vrcycling/Scripts/Devices/websocket.py` runs on its own and needs the Python packages `websockets` and `bleak`. It finds devices by name, so change the names at the top for other brands.

## 来源与致谢 / Credits

本项目在一个早期 VR 骑行项目的基础上继续开发。

This project builds on an earlier VR cycling project.

- 天空、地表、岩石和建筑贴图 / Skies, ground, rock and building textures: [Poly Haven](https://polyhaven.com/license) (CC0)
- 蓝牙连接 / Bluetooth: [BleWinrtDll](https://github.com/adabru/BleWinrtDll)
- 对话与语音模型 / Chat and speech models: Qwen3、Qwen3-TTS、SenseVoice
- 手部网格 / Hand mesh: Unity XR Hands

截图中的树木、部分岩石和建筑来自 Unity 的素材包，没有放进仓库。

Trees and some rocks and buildings in the screenshots come from Unity asset packages and are not included here.

## 许可 / Licence

本仓库暂未附开源许可证，代码供阅读和参考。如需使用，请先联系作者。第三方内容遵循各自的许可。

No open-source licence is attached yet. The code is here to read and refer to. Please contact the author before reusing it. Third-party content keeps its own licence.
