using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace HourBasket.App.Services;

internal static class Announcement
{
    /// <summary>Makes a screen reader say a text that changed. The text needs a LiveSetting.</summary>
    public static void Announce(this TextBlock text)
    {
        text.UpdateLayout();
        FrameworkElementAutomationPeer.CreatePeerForElement(text).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
