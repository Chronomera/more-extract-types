using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const int DrawerPoseSize = 7;
    private DrawerHandoff? observedDrawers;

    internal DrawerHandoff GetDrawerHandoff()
    {
        var seats = new int[drawers.Count];
        var homes = new float[drawers.Count * DrawerPoseSize];
        for (var i = 0; i < drawers.Count; i++)
        {
            var drawer = drawers[i];
            var home = drawer.Home;
            var start = i * DrawerPoseSize;
            seats[i] = drawer.Slot is { } slot ? drawerSlots.IndexOf(slot) : -1;
            homes[start] = home.position.x;
            homes[start + 1] = home.position.y;
            homes[start + 2] = home.position.z;
            homes[start + 3] = home.rotation.x;
            homes[start + 4] = home.rotation.y;
            homes[start + 5] = home.rotation.z;
            homes[start + 6] = home.rotation.w;
        }
        return new(drawerHomesAssigned, seats, homes);
    }

    internal void ObserveDrawerHandoff(DrawerHandoff state, int seated)
    {
        if (state.Seats.Length != drawers.Count || state.Homes.Length != drawers.Count * DrawerPoseSize ||
            state.Homes.Any(value => !float.IsFinite(value)))
            return;
        var mask = 0;
        foreach (var seat in state.Seats)
        {
            if (seat == -1)
                continue;
            if ((uint)seat >= drawerSlots.Count || (mask & (1 << seat)) != 0)
                return;
            mask |= 1 << seat;
        }
        if (mask != seated)
            return;
        for (var i = 0; i < drawers.Count; i++)
        {
            var home = ReadDrawerHome(state.Homes, i);
            var rotationLength = Quaternion.Dot(home.rotation, home.rotation);
            if (home.position.sqrMagnitude > 1_000_000f || rotationLength is < 0.9f or > 1.1f)
                return;
        }
        observedDrawers = state;
    }

    internal bool RestoreObservedDrawers()
    {
        if (observedDrawers is not { } state || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated)
            return false;
        observedDrawers = null;
        RefreshDrawerWorld(LevelGenerator.Instance);
        drawerHomesAssigned = state.HomesAssigned;
        foreach (var slot in drawerSlots)
            slot.Drawer = null;
        for (var i = 0; i < drawers.Count; i++)
        {
            var drawer = drawers[i];
            drawer.Home = ReadDrawerHome(state.Homes, i);
            drawer.HomeModule = (drawer.Home.position - drawer.CabinetHome).sqrMagnitude > 0.01f
                ? FindDrawerHomeModule(machinery.TransformPoint(drawer.Home.position)) : null;
            var seatIndex = state.Seats[i];
            drawer.Slot = null;
            if (seatIndex < 0)
                continue;
            var slot = drawerSlots[seatIndex];
            slot.Drawer = drawer;
            drawer.Slot = slot;
            drawer.BeamHolder = null;
            drawer.DockSettlesAt = Time.fixedTime + DrawerDockGrace;
            drawer.ReadyOnDock = (ReadyDrawerMask & (1 << seatIndex)) != 0;
            drawer.Body.constraints = RigidbodyConstraints.FreezeAll;
            drawer.Body.isKinematic = true;
            drawer.Physical.Teleport(machinery.TransformPoint(slot.Position), machinery.rotation);
        }
        activeDrawerSlot = remoteDrawerSlot >= 0 && drawerSlots[remoteDrawerSlot].Drawer is { } active &&
            drawers.IndexOf(active) == remoteDrawer ? remoteDrawerSlot : -1;
        remoteDrawerSlot = remoteDrawer = -1;
        RefreshDrawerControls(SeatedDrawerMask);
        return true;
    }

    private static Pose ReadDrawerHome(float[] data, int index)
    {
        var start = index * DrawerPoseSize;
        return new(new Vector3(data[start], data[start + 1], data[start + 2]),
            new Quaternion(data[start + 3], data[start + 4], data[start + 5], data[start + 6]));
    }
}

internal readonly record struct DrawerHandoff(bool HomesAssigned, int[] Seats, float[] Homes);
