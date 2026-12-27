// Translate only the visible Windows menu caption. Leave the original command
// keys intact so selection still reaches the same handler in every state.
public static class TianyiTrayLabels
{
    public static string Display(string label)
    {
        if (string.IsNullOrEmpty(label)) return label;
        bool marked = label.Length > 1 && label[1] == ' ' && (label[0] == '✔' || label[0] == '✖');
        string key = marked ? label.Substring(2) : label;
        string caption = key switch
        {
            "Import VRM" => "导入 VRM 模型",
            "Take Screenshot" => "截图",
            "Trim Now (Debug)" => "立即清理内存（调试）",
            "Resize Window" => "切换窗口大小",
            "Move To Main Monitor" => "移至主显示器",
            "Force Stop Dance Player" => "强制停止舞蹈",
            "Enable Dancing" => "随音乐表演",
            "Enable Hand Holding" => "牵手互动",
            "Enable Mouse Tracking" => "视线跟随鼠标",
            "Enable Top Most" => "窗口置顶",
            "Enable Particles" => "粒子特效",
            "Enable Bloom" => "泛光效果",
            "Enable Ambient Occlusion" => "环境光遮蔽",
            "Enable IK Fix" => "逆向运动学修正",
            "Enable Window Sitting" => "坐在窗口边缘",
            "Show App in Taskbar" => "在任务栏显示桌宠",
            "Hide App from Taskbar" => "从任务栏隐藏桌宠",
            "Quit MateEngine" => "退出桌宠",
            _ => key
        };
        return marked ? label.Substring(0, 2) + caption : caption;
    }
}
