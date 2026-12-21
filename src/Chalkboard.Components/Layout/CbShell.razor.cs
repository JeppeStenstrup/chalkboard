namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbShell
{
    [Parameter] public bool SidebarCollapsed { get; set; }
    [Parameter] public bool MobileSidebarOpen { get; set; }
    [Parameter] public RenderFragment? Sidebar { get; set; }
    [Parameter] public RenderFragment? TopbarLeft { get; set; }
    [Parameter] public RenderFragment? TopbarRight { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public RenderFragment? Overlay { get; set; }
}
