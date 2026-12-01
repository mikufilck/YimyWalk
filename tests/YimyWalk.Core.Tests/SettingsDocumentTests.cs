using System.Text;
using YimyWalk.Core.Settings;
using YimyWalk.Core.Simulation;

namespace YimyWalk.Core.Tests;

public sealed class SettingsDocumentTests
{
    [Fact]
    public void DefaultsAreSafeAndValid()
    {
        var settings = SettingsDocument.Defaults;

        Assert.Equal(1, settings.SchemaVersion);
        Assert.Equal("咿米_Yimy", settings.SelectedRoleId);
        Assert.Equal(1f, settings.Scale);
        Assert.Equal(1f, settings.ActivityRate);
        Assert.True(settings.DefaultWalkEnabled);
        Assert.True(settings.DefaultDialogueEnabled);
        Assert.True(settings.DialogueEnabled);
        Assert.True(settings.HungerEnabled);
        Assert.Equal(1f, settings.HungerRate);
        Assert.Equal(0.2f, settings.JumpDesire);
        Assert.Equal(0.12f, settings.ClimbDesire);
        Assert.Equal(0.2f, settings.WindowJumpDesire);
        Assert.False(settings.ExternalEventsEnabled);
        Assert.True(settings.WindowLandingEnabled);
        Assert.False(settings.HideInFullscreen);
        Assert.Null(settings.PetRoster);
        Assert.Null(settings.PreferredDisplayId);
        Assert.Null(settings.WarningLimit);
        Assert.True(settings.TryValidate(out var error), error);
    }

    [Theory]
    [InlineData("{\"schemaVersion\":2}")]
    [InlineData("{\"selectedRoleId\":\"\"}")]
    [InlineData("{\"scale\":0.01}")]
    [InlineData("{\"scale\":NaN}")]
    [InlineData("{\"scale\":1e999}")]
    [InlineData("{\"activityRate\":5}")]
    [InlineData("{\"jumpDesire\":-0.1}")]
    [InlineData("{\"climbDesire\":1.1}")]
    [InlineData("{\"windowJumpDesire\":-0.1}")]
    [InlineData("{\"windowJumpDesire\":1.1}")]
    [InlineData("{\"warningLimit\":0}")]
    [InlineData("{\"warningLimit\":10001}")]
    [InlineData("{\"petRoster\":[null]}")]
    [InlineData("{\"petRoster\":[{\"roleId\":\"../slime\"}]}")]
    [InlineData("{\"petRoster\":[{\"roleId\":\"slime\",\"scaleOverride\":0}]}")]
    public void InvalidValuesReturnDefaults(string json)
    {
        var parsed = SettingsDocument.TryParse(Encoding.UTF8.GetBytes(json), out var settings, out var error);

        Assert.False(parsed);
        Assert.Equal(SettingsDocument.Defaults, settings);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void UnknownPropertiesAreRejected()
    {
        var json = Encoding.UTF8.GetBytes("{\"unknown\":true}");

        Assert.False(SettingsDocument.TryParse(json, out var settings, out _));
        Assert.Equal(SettingsDocument.Defaults, settings);
    }

    [Fact]
    public void ValidDocumentRoundTripsAsUtf8Json()
    {
        var original = SettingsDocument.Defaults with
        {
            SelectedRoleId = "slime",
            Scale = 1.5f,
            ActivityRate = 0.75f,
            DialogueEnabled = false,
            HungerEnabled = false,
            HungerRate = 0.5f,
            WindowJumpDesire = 0.85f,
            ExternalEventsEnabled = true,
            WindowLandingEnabled = true,
            PreferredDisplayId = "DISPLAY1",
            WarningLimit = 250
        };

        var json = SettingsDocument.Serialize(original);

        Assert.True(SettingsDocument.TryParse(json, out var roundTripped, out var error), error);
        Assert.Equal(original, roundTripped);
        Assert.Contains("\"selectedRoleId\": \"slime\"", Encoding.UTF8.GetString(json));
    }

    [Fact]
    public void DesireSettingsRoundTripAndPreserveValidUserRole()
    {
        var json = Encoding.UTF8.GetBytes("{\"selectedRoleId\":\"custom-cat\",\"jumpDesire\":0.4,\"climbDesire\":0}");
        Assert.True(SettingsDocument.TryParse(json, out var value, out var error), error);
        Assert.Equal("custom-cat", value.SelectedRoleId);
        var saved = Encoding.UTF8.GetString(SettingsDocument.Serialize(value));
        Assert.Contains("\"jumpDesire\": 0.4", saved);
        Assert.Contains("\"climbDesire\": 0", saved);
        Assert.Contains("\"windowJumpDesire\": 0.2", saved);
    }

    [Fact]
    public void OldSettingsAcquireWindowJumpDesireDefault()
    {
        Assert.True(SettingsDocument.TryParse("{}"u8, out var value, out _));
        var saved = Encoding.UTF8.GetString(SettingsDocument.Serialize(value));
        Assert.Contains("\"windowJumpDesire\": 0.2", saved);
    }

    [Fact]
    public void OldSettingsAcquireDesireDefaults()
    {
        Assert.True(SettingsDocument.TryParse("{}"u8, out var value, out _));
        var saved = Encoding.UTF8.GetString(SettingsDocument.Serialize(value));
        Assert.Contains("\"jumpDesire\": 0.2", saved);
        Assert.Contains("\"climbDesire\": 0.12", saved);
    }

    [Fact]
    public void FullscreenSettingAndRosterRoundTripWithAnExplicitEmptyRoster()
    {
        var entries = new[]
        {
            new PetRosterEntry("咿米_Yimy", 1.25f, new PetBehaviorOverrides(WalkOverride: BooleanOverride.Disabled, JumpDesireOverride: 0.4f)),
            new PetRosterEntry("slime", null, null)
        };
        var original = SettingsDocument.Defaults with { HideInFullscreen = true, PetRoster = entries };
        Assert.True(SettingsDocument.TryParse(SettingsDocument.Serialize(original), out var restored, out var error), error);
        Assert.True(restored.HideInFullscreen);
        Assert.Equal(entries, restored.PetRoster);
        Assert.True(SettingsDocument.TryParse("{\"petRoster\":[]}"u8, out restored, out error), error);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<PetRosterEntry>>(restored.PetRoster));
    }
}
