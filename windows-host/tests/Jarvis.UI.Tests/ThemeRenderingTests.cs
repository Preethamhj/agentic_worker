using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FluentAssertions;
using Xunit;

namespace Jarvis.UI.Tests;

public sealed class ThemeRenderingTests
{
    [Fact]
    public async Task GlassCardStyle_CanBeAppliedWithoutATypeError()
    {
        await RunOnStaAsync(() =>
        {
            var theme = LoadTheme();
            var card = new Border { Style = (Style)theme["GlassCardStyle"] };

            card.CornerRadius.Should().Be(new CornerRadius(18));
        });
    }

    [Fact]
    public async Task TabTemplate_DisplaysHeaderRatherThanPageContent()
    {
        await RunOnStaAsync(() =>
        {
            var theme = LoadTheme();
            var tab = new TabItem
            {
                Style = (Style)theme[typeof(TabItem)],
                Header = "Task",
                Content = new TextBlock { Text = "Page content" }
            };
            tab.ApplyTemplate();
            tab.Measure(new Size(400, 200));
            var border = (Border)VisualTreeHelper.GetChild(tab, 0);
            var header = (ContentPresenter)border.Child;

            header.Content.Should().Be("Task");
        });
    }

    private static ResourceDictionary LoadTheme() =>
        (ResourceDictionary)Application.LoadComponent(
            new Uri("/Jarvis.UI;component/Themes/VioletTheme.xaml", UriKind.Relative));

    private static async Task RunOnStaAsync(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
