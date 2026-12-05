namespace YimyWalk.App.Windows;

/// <summary>Shared focus and input behavior for transient desktop artwork.</summary>
internal abstract class PassiveLayeredWindow : Form
{
    protected PassiveLayeredWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE
                | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT;
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg is NativeMethods.WM_MOUSEACTIVATE or NativeMethods.WM_NCHITTEST)
        {
            message.Result = message.Msg == NativeMethods.WM_MOUSEACTIVATE
                ? (IntPtr)NativeMethods.MA_NOACTIVATE
                : (IntPtr)NativeMethods.HTTRANSPARENT;
            return;
        }
        base.WndProc(ref message);
    }

    protected void ShowAtCurrentPosition(bool topMost)
    {
        var zOrder = topMost ? NativeMethods.HWND_TOPMOST : IntPtr.Zero;
        uint flags = NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOACTIVATE;
        if (!topMost) flags |= NativeMethods.SWP_NOZORDER;
        if (!NativeMethods.SetWindowPos(Handle, zOrder, 0, 0, 0, 0, flags))
            throw new System.ComponentModel.Win32Exception();
    }
}
