using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Widgets;
using PcSensorStudio.Core.Widgets;
using PcSensorStudio.HWiNFO;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Tests;

/// <summary>Polices ajoutées depuis un fichier, avec celles de Windows.</summary>
public class FontTests
{
    // Dossier de réglages réservé aux tests : FontLibrary efface les polices inutilisées du sien.
    static FontTests() => Environment.SetEnvironmentVariable("PCSENSORSTUDIO_TEST", "1");

    [Fact]
    public void Removing_the_chosen_font_selects_the_default_one() => OnUiThread(() =>
    {
        FontOption standard = new(null, "Défaut", new FontFamily("Segoe UI")), arial = new("Arial", "Arial", new FontFamily("Arial"));
        IReadOnlyList<FontOption> wanted = [standard, arial];
        var fonts = new FontList(() => wanted);
        var list = new ListBox { ItemsSource = fonts.Shown, SelectedItem = arial };
        list.SelectionChanged += (_, _) => Assert.NotNull(list.SelectedItem);

        wanted = [standard];
        fonts.Refresh(() => list.SelectedItem = fonts.Find(null));

        Assert.Equal(standard, list.SelectedItem);
        Assert.Equal([standard], fonts.Shown);
    });

    [Theory]
    [InlineData("seguisb.ttf")]
    [InlineData("segoeuib.ttf")]
    public void Regular_font_uses_the_heavier_file_chosen_with_it(string heavier) => OnUiThread(() =>
    {
        UseTestSettings();

        var names = FontLibrary.AddFiles([WindowsFont("segoeui.ttf"), WindowsFont(heavier)]);

        // Les valeurs et les titres sont en Semibold.
        var typeface = new Typeface(FontLibrary.Resolve(names[0]), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        Assert.True(typeface.TryGetGlyphTypeface(out var glyphs));
        Assert.False(typeface.IsBoldSimulated);
        Assert.Equal(heavier, Path.GetFileName(glyphs.FontUri.LocalPath), ignoreCase: true);
    });

    [Fact]
    public void Open_panel_editor_follows_the_added_fonts() => OnUiThread(() =>
    {
        var settings = UseTestSettings();
        using var source = new HwinfoSensorSource(TimeSpan.FromSeconds(1));
        var hub = new SensorHub(source, Dispatcher.CurrentDispatcher);
        using var manager = new WidgetManager(new JsonWidgetStore(TestFile("widgets.json")), hub, settings);
        var widget = new WidgetDefinition { Kind = WidgetKind.Panel, IsVisible = false, Items = [new WidgetItem { Kind = WidgetItemKind.Text, Label = "CPU", Panel = new PanelElement() }] };
        manager.Add(widget);
        using var editor = new WidgetEditorViewModel(manager, hub, widget.Id, () => { });

        var name = FontLibrary.AddFiles([WindowsFont("segoeuil.ttf")])[0];
        Assert.Contains(editor.Panel!.Selected!.FontOptions, f => f.Name == name);

        FontLibrary.Remove(name);
        Assert.DoesNotContain(editor.Panel!.Selected!.FontOptions, f => f.Name == name);
    });

    private static SettingsService UseTestSettings()
    {
        Assert.Equal("PC Sensor Studio Test", AppPaths.AppName);
        _ = Application.Current ?? new Application();
        var settings = new SettingsService(new JsonSettingsStore(TestFile("settings.json")));
        FontLibrary.Initialize(settings);
        return settings;
    }

    private static string TestFile(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, name);
        File.Delete(path);
        return path;
    }

    private static string WindowsFont(string file) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), file);

    /// <summary>WPF exige un fil « STA », que xUnit ne fournit pas.</summary>
    private static void OnUiThread(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
