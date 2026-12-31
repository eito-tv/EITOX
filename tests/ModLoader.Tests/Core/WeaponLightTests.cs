using System.Buffers.Binary;
using ModLoader.Core;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Core;

public sealed class WeaponLightTests
{
    [Fact]
    public void ThePointOfTheLightIsNoLongerFoundAndNothingElseChanges()
    {
        var model = FakeModel.Weapon(7, "muzzle_flash", "flashlight", "attach_camera");
        var before = (byte[])model.Clone();

        var free = WeaponLight.Free(model);

        Assert.Equal(["muzzle_flash", "lashlight", "attach_camera"], FakeModel.PointsOf(free));
        Assert.Equal(before, model); // the one read from the game is not touched
        Assert.Equal(7, WeaponLight.BuildOf(free));
        Assert.Single(Enumerable.Range(0, model.Length), i => model[i] != free[i]);
        Assert.Same(free, WeaponLight.Free(free));
    }

    [Fact]
    public void WhatIsNotAWeaponWithLightIsLeftAlone()
    {
        byte[][] others = [[], [1, 2, 3], "nada de nada"u8.ToArray(), FakeModel.Weapon(1, "muzzle_flash", "flashlight_glow"), FakeModel.Weapon(1)];

        Assert.All(others, o => Assert.Same(o, WeaponLight.Free(o)));
    }

    [Theory]
    [InlineData(240, int.MaxValue)] // how many
    [InlineData(240, -1)]
    [InlineData(244, int.MaxValue)] // where they are
    [InlineData(244, -5)]
    [InlineData(248, int.MaxValue)] // where its name is
    [InlineData(248, int.MinValue)]
    public void ADamagedModelIsNotReadOutside(int at, int value)
    {
        var model = FakeModel.Weapon(1, "flashlight");
        BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(at), value);

        Assert.InRange(WeaponLight.Free(model).Length, model.Length, model.Length);
    }

    [Theory]
    [InlineData("models/v_models/v_rifle.mdl", true)]
    [InlineData("models/weapons/melee/v_bat.mdl", true)]
    [InlineData("models/w_models/weapons/w_rifle.mdl", false)]
    [InlineData("models/v_models/v_rifle.vvd", false)]
    [InlineData("materials/v_rifle.mdl", false)]
    public void OnlyWhatIsHeldInTheHand(string path, bool isHeld) => Assert.Equal(isHeld, WeaponLight.IsHeld(path));
}
