# 原创战斗声音与材质反馈

2026.10.15 更新：目前共有 65 个单声道效果及 3 条同步的 20 秒立体声行动音乐。新增 10 把武器的原创合成声音由 `Tools/Audio/create_arsenal_audio.py` 生成；`create_operation_audio.py` 生成探索、交战、撤离音乐并精修步枪、手枪与机枪音效。ESC 设置分别调整总音量、战斗音效、环境与音乐。以下为此前基础音效的制作记录。

`Tools/Audio/create_combat_audio.py` 使用 NumPy 分层合成并输出 55 个原创单声道 PCM 音效，运行资源在 `Assets/Resources/Audio/Combat/`。未使用商业游戏录音。生成时固定随机种子，检查所有声音非静音、无削波，统计在 `CombatAudioManifest.json`。

19 种武器各有音效，另外有换弹三个阶段、四种脚下材质的双变体、土/石/木/金属/甲壳命中、呼援、死亡、落地、爆炸和两种阵营环境底声。短声音采用 22.05kHz；Importer 设置 PCM、DecompressOnLoad 和 preload，部署异步预载，避免第一枪临时解码。

`CombatAudio` 全任务共用 24 个声音通道和一个环境底声。距离裁剪、优先级取舍和每 0.12 秒一次遮挡查询控制混战开销；暂停/恢复保留播放进度，退出或重新部署清理实例。暂停菜单的战斗音量范围为 0–100%，默认 72%。

`CombatPresentation` 从实际位移、生命、换弹阶段和离地状态触发脚步/受伤/换弹/落地反馈；40 个共用材质的弹痕逐渐消退。弹痕随被命中碰撞体失效而收起，水面生成涟漪。`CombatExplosionEffects` 使用三个共享粒子发射器和两盏无阴影灯，取代每次爆炸创建多个临时物体。

自检入口：`MiniHelldivers.Editor.CombatFeedbackValidation.Run`。实机渲染预览在 `Previews/`，验证结果见 `../SixUpgradesFeedbackValidation.md`。音频调度、PCM 和设备播放已经检查；合成音色与整体混音仍适合通过实际游玩继续打磨。
