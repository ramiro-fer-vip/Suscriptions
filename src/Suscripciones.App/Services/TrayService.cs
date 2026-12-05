using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Suscripciones.Core.Localization;

namespace Suscripciones.App.Services;

/// <summary>Icono en la bandeja del sistema (barra de Windows) con menú de acceso rápido y notificaciones.</summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Icon _appIcon;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _openItem, _addItem, _checkItem, _exitItem;

    public event Action? ShowRequested;
    public event Action? AddSubscriptionRequested;
    public event Action? CheckAlertsRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        _appIcon = LoadIcon();

        _statusItem = new ToolStripMenuItem(Loc.T("App_Title")) { Enabled = false };
        _openItem = new ToolStripMenuItem(null, null, (_, _) => ShowRequested?.Invoke());
        _addItem = new ToolStripMenuItem(null, null, (_, _) => AddSubscriptionRequested?.Invoke());
        _checkItem = new ToolStripMenuItem(null, null, (_, _) => CheckAlertsRequested?.Invoke());
        _exitItem = new ToolStripMenuItem(null, null, (_, _) => ExitRequested?.Invoke());
        var menu = new ContextMenuStrip { ShowImageMargin = false };
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_openItem);
        menu.Items.Add(_addItem);
        menu.Items.Add(_checkItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exitItem);
        UpdateTexts();

        _icon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = Loc.T("App_Title"),
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowRequested?.Invoke();
        };
        _icon.BalloonTipClicked += (_, _) => ShowRequested?.Invoke();
    }

    /// <summary>Traduce las entradas fijas del menú al idioma actual.</summary>
    public void UpdateTexts()
    {
        _openItem.Text = Loc.T("Tray_Open");
        _addItem.Text = Loc.T("Tray_Add");
        _checkItem.Text = Loc.T("Tray_Check");
        _exitItem.Text = Loc.T("Tray_Exit");
    }

    /// <summary>Actualiza el texto del tooltip y de la primera línea del menú.</summary>
    public void SetStatus(string text)
    {
        // El tooltip de NotifyIcon admite como máximo 127 caracteres.
        var tip = text.Length > 120 ? text[..120] : text;
        _icon.Text = tip;
        _statusItem.Text = text.Length > 60 ? text[..60] + "…" : text;
    }

    public void Notify(string title, string message)
    {
        _icon.BalloonTipTitle = title;
        _icon.BalloonTipText = message;
        _icon.BalloonTipIcon = ToolTipIcon.Info;
        _icon.ShowBalloonTip(10_000);
    }

    private static Icon LoadIcon()
    {
        try
        {
            var info = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (info is not null)
            {
                using var stream = info.Stream;
                using var full = new Icon(stream);
                // Usa el tamaño de bandeja del sistema, eligiendo el frame del ICO multi-resolución.
                var side = Math.Max(SystemInformation.SmallIconSize.Width, 16);
                return new Icon(full, new Size(side, side));
            }
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
        }
        return SystemIcons.Application;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
        _appIcon.Dispose();
    }
}
