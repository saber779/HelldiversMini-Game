# 信息素呼援虫

`PheromoneCaller.blend` 是可编辑的骨架模型，具有六条腿、独立头部和下颚，以及背部信息素囊与排气口；导出包含两级蒙皮 LOD。

游戏中它固定驻守在虫巢附近，发现玩家后进行 2.3 秒呼援前摇，释放橙黄色信息素烟雾。眩晕或击杀可打断前摇。成功呼援会在附近形成带土尘提示的地下突破口，虫群逐个钻出；全局呼援冷却为随机 65–100 秒，并受全图存活上限约束。没有存活虫巢时不会继续呼援。

重建指定模型：`blender --background --python Tools/Blender/create_enemy_roster.py -- <项目绝对路径> PheromoneCaller`。
