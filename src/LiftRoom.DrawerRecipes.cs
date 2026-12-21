using HarmonyLib;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    // Leave a small margin inside the physical runners, walls and cargo-height limit.
    private const float RecipeWidth = 0.98f;
    private const float RecipeDepth = 0.66f;
    private const float RecipeHeight = 0.41f;
    private const float PackingGap = 0.035f;
    private const int MaximumRecipeKeyLength = 200;
    private int replicatedDrawerSeats = -1;
    private static readonly StringComparer RecipeNames = StringComparer.OrdinalIgnoreCase;
    private static readonly AccessTools.FieldRef<ValuableDirector, bool> LevelLootReady =
        AccessTools.FieldRefAccess<ValuableDirector, bool>("setupComplete");
    private static readonly AccessTools.FieldRef<PhysGrabHinge, Transform> DoorPivot =
        AccessTools.FieldRefAccess<PhysGrabHinge, Transform>("hingePoint");
    private static readonly AccessTools.FieldRef<PhysGrabHinge, HingeJoint> NativeDoorJoint =
        AccessTools.FieldRefAccess<PhysGrabHinge, HingeJoint>("joint");
    private static readonly AccessTools.FieldRef<PhysGrabHinge, bool> NativeDoorBroken =
        AccessTools.FieldRefAccess<PhysGrabHinge, bool>("broken");
    private static readonly AccessTools.FieldRef<PhysGrabHinge, Quaternion> NativeDoorRestRotation =
        AccessTools.FieldRefAccess<PhysGrabHinge, Quaternion>("restRotation");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> DrawerVisitorDead =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("deadSet");

    private PhysGrabHinge[]? drawerEntranceDoors;
    private int[] drawerRecipes = [];
    private string[] drawerRecipeKeys = [];
    private float nextPortraitSearch;

    internal bool DrawerRecipesInitialized => drawerRecipes.Length != 0;
    internal int[] DrawerRecipeIds => drawerRecipes;
    internal string[] DrawerRecipeKeys => drawerRecipeKeys;
    internal int AvailableDrawerMask { get; private set; }

    private void InitializeDrawerRecipes()
    {
        if (DrawerRecipesInitialized || !ValuableDirector.instance || !LevelLootReady(ValuableDirector.instance) ||
            !DrawerRoomOpened())
            return;

        var choices = new List<DrawerChoice>();
        foreach (var valuable in FindObjectsByType<ValuableObject>(FindObjectsSortMode.InstanceID))
        {
            if (valuable.gameObject.scene != gameObject.scene || !valuable.TryGetComponent<PhysGrabObject>(out var physical) ||
                !ValuableData.TryRead(physical, out var item) || item.Dollars == 0 || DrawerIdentity(physical) == 0 ||
                !TryDrawerDimensions(physical.rb, out var size))
                continue;
            var key = DrawerPrefabName(valuable.name);
            if (ValidRecipeKey(key))
                choices.Add(new DrawerChoice(item, key, size));
        }

        // A framed object must be visually distinguishable from the other requests.
        var pool = choices.OrderBy(choice => choice.Size.x * choice.Size.y * choice.Size.z)
            .GroupBy(choice => DrawerCaption(choice.PrefabName), RecipeNames).Select(group => group.First())
            .Take(32).ToArray();
        var pairs = SelectDrawerPairs(pool, drawerSlots.Count);
        drawerRecipes = new int[drawerSlots.Count * 2];
        drawerRecipeKeys = new string[drawerRecipes.Length];
        Array.Fill(drawerRecipeKeys, string.Empty);
        for (var i = 0; i < pairs.Count; i++)
        {
            var (first, second) = pairs[i];
            AssignDrawerItem(i * 2, pool[first]);
            AssignDrawerItem(i * 2 + 1, pool[second]);
            AvailableDrawerMask |= 1 << i;
        }

        if (Plugin.Settings.Debug)
            Plugin.Log.LogInfo($"Conveyor assigned {pairs.Count} prefab pairs from {choices.Count} small live valuables after the entrance opened.");
    }

    private void AssignDrawerItem(int index, DrawerChoice choice)
    {
        drawerRecipes[index] = DrawerIdentity(choice.Item.Physical);
        drawerRecipeKeys[index] = choice.PrefabName;
        PopulateDrawerPortrait(drawerSlots[index / 2].Controls.Portraits[index % 2], choice.PrefabName, choice.Item.Valuable);
    }

    private bool DrawerRoomOpened()
    {
        const float seam = -RoomWidth * 0.5f;
        if (drawerEntranceDoors is null)
        {
            var layer = LayerMask.NameToLayer("PhysGrabObjectHinge");
            var hits = Physics.OverlapBox(transform.TransformPoint(new Vector3(0f, 1.22f, seam)), new(2.10f, 1.18f, 1.50f),
                transform.rotation, layer < 0 ? Physics.AllLayers : 1 << layer, QueryTriggerInteraction.Ignore);
            drawerEntranceDoors = hits.Select(collider => collider.GetComponentInParent<PhysGrabHinge>()).Where(hinge =>
            {
                if (!hinge || !DoorPivot(hinge))
                    return false;
                var pivot = transform.InverseTransformPoint(DoorPivot(hinge).position);
                return Mathf.Abs(pivot.x) < 2.15f && Mathf.Abs(pivot.z - seam) < 0.85f;
            }).Distinct().ToArray();
        }

        if (drawerEntranceDoors.Length != 0)
            return drawerEntranceDoors.Any(DrawerDoorOpened);

        return SemiFunc.PlayerGetList()?.Any(avatar =>
        {
            if (!avatar || !avatar.gameObject.activeInHierarchy || DrawerVisitorDead(avatar) || avatar.gameObject.scene != gameObject.scene)
                return false;
            var local = transform.InverseTransformPoint(avatar.transform.position);
            return Mathf.Abs(local.x) < 7.15f && local.z > seam + 0.40f && local.z < 7.15f && local.y is > -0.25f and < 4.8f;
        }) == true;
    }

    private static bool DrawerDoorOpened(PhysGrabHinge hinge)
    {
        if (!hinge || NativeDoorBroken(hinge))
            return true;
        var joint = NativeDoorJoint(hinge);
        if (joint && float.IsFinite(joint.angle) && Mathf.Abs(joint.angle) >= 16f)
            return true;

        // The native hinge also closes against this world rotation. Some hinges report NaN for angle.
        var rest = NativeDoorRestRotation(hinge);
        if (Quaternion.Dot(rest, rest) is < 0.95f or > 1.05f)
            return false;
        return Quaternion.Angle(rest, hinge.transform.rotation) >= 16f;
    }

    private static int DrawerIdentity(PhysGrabObject physical)
    {
        if (!SemiFunc.IsMultiplayer())
            return physical.GetInstanceID();
        return physical.TryGetComponent<PhotonView>(out var view) ? Mathf.Max(0, view.ViewID) : 0;
    }

    private static bool TryDrawerDimensions(Rigidbody body, out Vector3 size)
    {
        size = default;
        if (!body.detectCollisions)
            return false;
        var found = false;
        var bounds = new Bounds();
        foreach (var collider in body.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != body)
                continue;
            if (found)
                bounds.Encapsulate(collider.bounds);
            else
                bounds = collider.bounds;
            found = true;
        }
        size = bounds.size;
        return found && size.sqrMagnitude > 0.0001f && size.y <= RecipeHeight &&
            ((size.x <= RecipeWidth && size.z <= RecipeDepth) || (size.z <= RecipeWidth && size.x <= RecipeDepth));
    }

    private static List<(int First, int Second)> SelectDrawerPairs(DrawerChoice[] pool, int slots)
    {
        var edges = new uint[pool.Length];
        for (var a = 0; a < pool.Length; a++)
        for (var b = a + 1; b < pool.Length; b++)
        {
            if (!FitsTogether(pool[a].Size, pool[b].Size))
                continue;
            edges[a] |= 1u << b;
            edges[b] |= 1u << a;
        }

        var best = new List<(int, int)>(slots);
        var current = new List<(int, int)>(slots);
        var remainingSearch = 12_000;
        Search(pool.Length == 32 ? uint.MaxValue : (1u << pool.Length) - 1u);
        return best;

        void Search(uint available)
        {
            if (current.Count > best.Count)
            {
                best.Clear();
                best.AddRange(current);
            }
            if (best.Count == slots || available == 0 || remainingSearch-- <= 0)
                return;

            var first = -1;
            var leastPartners = int.MaxValue;
            var candidates = 0;
            for (var i = 0; i < pool.Length; i++)
            {
                var bit = 1u << i;
                if ((available & bit) == 0)
                    continue;
                var partners = DrawerBitCount(edges[i] & available);
                if (partners == 0)
                {
                    available &= ~bit;
                    continue;
                }
                candidates++;
                if (partners < leastPartners)
                {
                    first = i;
                    leastPartners = partners;
                }
            }
            if (first < 0 || current.Count + candidates / 2 <= best.Count)
                return;

            var others = available & ~(1u << first);
            var matches = edges[first] & others;
            for (var partner = 0; partner < pool.Length && remainingSearch > 0 && best.Count < slots; partner++)
            {
                if ((matches & (1u << partner)) == 0)
                    continue;
                current.Add((first, partner));
                Search(others & ~(1u << partner));
                current.RemoveAt(current.Count - 1);
            }
            Search(others);
        }
    }

    private static int DrawerBitCount(uint mask)
    {
        var count = 0;
        for (; mask != 0; mask &= mask - 1u)
            count++;
        return count;
    }

    private static bool FitsTogether(Vector3 a, Vector3 b) =>
        FitsOrientation(a.x, a.z, b.x, b.z) || FitsOrientation(a.z, a.x, b.x, b.z) ||
        FitsOrientation(a.x, a.z, b.z, b.x) || FitsOrientation(a.z, a.x, b.z, b.x);

    private static bool FitsOrientation(float ax, float az, float bx, float bz) =>
        (ax + bx + PackingGap <= RecipeWidth && Mathf.Max(az, bz) <= RecipeDepth) ||
        (az + bz + PackingGap <= RecipeDepth && Mathf.Max(ax, bx) <= RecipeWidth);

    private bool DrawerSocketAvailable(int index) => index >= 0 && index < drawerSlots.Count &&
        (AvailableDrawerMask & ~CompletedDrawerMask & (1 << index)) != 0;

    private bool MatchesDrawerRecipe(int index)
    {
        if (drawerContents.Count != 2)
            return false;
        var a = DrawerPrefabName(drawerContents[0].Valuable.name);
        var b = DrawerPrefabName(drawerContents[1].Valuable.name);
        var expectedA = drawerRecipeKeys[index * 2];
        var expectedB = drawerRecipeKeys[index * 2 + 1];
        return (RecipeNames.Equals(a, expectedA) && RecipeNames.Equals(b, expectedB)) ||
            (RecipeNames.Equals(a, expectedB) && RecipeNames.Equals(b, expectedA));
    }

    private void RefreshDrawerReadiness()
    {
        ReadyDrawerMask = 0;
        if (!DrawerRecipesInitialized)
            DrawerRejection = "OPENS WITH THE ROOM";
        else if (AvailableDrawerMask == 0)
            DrawerRejection = "NO PAIRS FIT THE DRAWERS";

        for (var index = 0; index < drawerSlots.Count; index++)
        {
            if (!DrawerSocketAvailable(index))
                continue;
            if (drawerSlots[index].Drawer is not { } drawer)
                continue;
            if (drawer.IsSettling)
            {
                // Keep the pre-snap indication while the cargo settles. Sending still reads the live load.
                if (drawer.ReadyOnDock)
                    ReadyDrawerMask |= 1 << index;
                continue;
            }
            if (ReadDrawerContents(drawer) is { } rejection)
                DrawerRejection ??= rejection;
            else if (MatchesDrawerRecipe(index))
                ReadyDrawerMask |= 1 << index;
            else
                DrawerRejection ??= "MATCH THE PICTURES BELOW THE SLOT";
        }
        RefreshDrawerControls(SeatedDrawerMask);
    }

    internal int ReadDrawerActivation()
    {
        if (ReadyDrawerMask == 0 || !SemiFunc.InputDown(InputKey.Interact))
            return -1;
        var camera = SemiFunc.MainCamera();
        if (!camera)
            return -1;
        return FindDrawerControl(new Ray(camera.transform.position, camera.transform.forward));
    }

    private int FindDrawerControl(Ray aim)
    {
        if (!Physics.Raycast(aim, out var hit, 3f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            return -1;
        for (var i = 0; i < drawerSlots.Count; i++)
        {
            if ((ReadyDrawerMask & (1 << i)) != 0 && hit.collider == drawerSlots[i].Controls.Button)
                return i;
        }
        return -1;
    }

    internal bool IsNearDrawerControl(int index, Vector3 position) => DrawerSocketAvailable(index) &&
        (drawerSlots[index].Controls.Button.ClosestPoint(position) - position).sqrMagnitude <= 3.5f * 3.5f;

    internal void ApplyDrawerState(int seated, int ready, int completed, int[] recipes, string[] keys)
    {
        if (drawerSlots.Count == 0 || recipes.Length != drawerSlots.Count * 2 || keys.Length != recipes.Length || recipes.Any(id => id < 0) ||
            recipes.Where(id => id != 0).Distinct().Count() != recipes.Count(id => id != 0))
            return;

        var newRecipes = !drawerRecipes.SequenceEqual(recipes) || !drawerRecipeKeys.SequenceEqual(keys, RecipeNames);
        if (newRecipes)
        {
            var available = 0;
            var unique = new HashSet<string>(RecipeNames);
            for (var i = 0; i < drawerSlots.Count; i++)
            {
                var first = i * 2;
                var second = first + 1;
                if (recipes[first] == 0 && recipes[second] == 0 && keys[first] == "" && keys[second] == "")
                    continue;
                if (recipes[first] == 0 || recipes[second] == 0 || !ValidRecipeKey(keys[first]) || !ValidRecipeKey(keys[second]) ||
                    !unique.Add(keys[first]) || !unique.Add(keys[second]))
                    return;
                available |= 1 << i;
            }
            drawerRecipes = recipes;
            drawerRecipeKeys = keys;
            AvailableDrawerMask = available;
            nextPortraitSearch = 0;
        }
        var previousCompletion = CompletedDrawerMask;
        CompletedDrawerMask |= completed & AvailableDrawerMask;
        seated &= AvailableDrawerMask;
        if (replicatedDrawerSeats >= 0)
        {
            var moved = (replicatedDrawerSeats ^ seated) & ~CompletedDrawerMask;
            for (var i = 0; i < drawerSlots.Count; i++)
                if ((moved & (1 << i)) != 0)
                    PlayDrawerHandling(drawerSlots[i].Position, (seated & (1 << i)) != 0);
            if (previousCompletion != CompletedDrawerMask)
            {
                MotionEnded();
                CompleteAudio();
            }
        }
        replicatedDrawerSeats = seated;
        ReadyDrawerMask = ready & AvailableDrawerMask & ~CompletedDrawerMask;
        RefreshDrawerPortraits();
        RefreshDrawerControls(seated);
    }

    private void RefreshDrawerPortraits()
    {
        if (Time.unscaledTime < nextPortraitSearch)
            return;
        nextPortraitSearch = Time.unscaledTime + 0.8f;
        ValuableObject[]? candidates = null;
        for (var i = 0; i < drawerRecipeKeys.Length; i++)
        {
            var key = drawerRecipeKeys[i];
            var portrait = drawerSlots[i / 2].Controls.Portraits[i % 2];
            if (key.Length == 0 || RecipeNames.Equals(portrait.PrefabName, key))
                continue;
            portrait.Caption.text = DrawerCaption(key);
            var source = PhotonView.Find(drawerRecipes[i]);
            if (source && source.gameObject.scene == gameObject.scene && source.TryGetComponent<ValuableObject>(out var original) &&
                RecipeNames.Equals(DrawerPrefabName(original.name), key) && PopulateDrawerPortrait(portrait, key, original))
                continue;

            candidates ??= FindObjectsByType<ValuableObject>(FindObjectsSortMode.None);
            var substitute = candidates.FirstOrDefault(item => item && item.gameObject.scene == gameObject.scene &&
                RecipeNames.Equals(DrawerPrefabName(item.name), key));
            if (substitute)
                PopulateDrawerPortrait(portrait, key, substitute!);
        }
    }

    private DrawerControls BuildDrawerControls(Vector3 socket, Material steel, Material backing, Material trim, Material amber,
        Material green)
    {
        var pedestal = Node(machinery, "Drawer activation panel", socket + new Vector3(0.78f, -0.13f, -0.64f));
        Box(pedestal, "Button shroud", Vector3.zero, new(0.31f, 0.29f, 0.14f), steel, false);
        var button = Box(pedestal, "Send this drawer", new(0f, 0f, -0.09f), new(0.25f, 0.23f, 0.075f), amber);
        var label = Text(pedestal, "Drawer command", new(0f, 0f, -0.132f), new(0.24f, 0.19f), 1.12f);
        label.color = new Color(0.96f, 0.93f, 0.79f);
        label.text = "WAIT";

        var portraits = new DrawerPortrait[2];
        for (var i = 0; i < portraits.Length; i++)
        {
            var frame = Node(machinery, "Requested valuable picture frame", socket + new Vector3((2f * i - 1f) * 0.32f, -0.20f, -0.64f));
            frame.localRotation = Quaternion.Euler(9f, 0f, 0f);
            Box(frame, "Picture frame", Vector3.zero, new(0.60f, 0.38f, 0.08f), trim, false);
            Box(frame, "Picture backing", new(0f, 0f, -0.049f), new(0.53f, 0.31f, 0.04f), backing, false);
            var title = Text(frame, "Requested item name", new(0f, -0.116f, -0.074f), new(0.50f, 0.10f), 1.23f);
            title.enableAutoSizing = true;
            title.fontSizeMin = 0.52f;
            title.fontSizeMax = 1.23f;
            title.overflowMode = TextOverflowModes.Ellipsis;
            title.text = "ON OPENING";
            title.color = new Color(0.89f, 0.93f, 0.78f);
            portraits[i] = new DrawerPortrait(Node(frame, "Item portrait", new(0f, 0.036f, -0.178f)), title);
        }
        return new DrawerControls(button.GetComponent<BoxCollider>(), button.GetComponent<MeshRenderer>(), label, amber, green, backing, portraits);
    }

    private void RefreshDrawerControls(int seated)
    {
        for (var i = 0; i < drawerSlots.Count; i++)
        {
            var slot = drawerSlots[i];
            var mask = 1 << i;
            var ready = (ReadyDrawerMask & mask) != 0;
            var completed = (CompletedDrawerMask & mask) != 0;
            var available = (AvailableDrawerMask & mask) != 0;
            var controls = slot.Controls;
            var material = ready ? controls.Green : !available || completed ? controls.Off : controls.Amber;
            var indicator = (seated & mask) != 0 && ready ? slot.Closed : available && !completed ? slot.Open : controls.Off;
            if (controls.Renderer.sharedMaterial != material)
                controls.Renderer.sharedMaterial = material;
            if (slot.Indicator.sharedMaterial != indicator)
                slot.Indicator.sharedMaterial = indicator;
            var label = completed ? "SENT" : ready ? "SEND" : !DrawerRecipesInitialized ? "WAIT" : available ? "LOAD" : "OFF";
            if (controls.Label.text != label)
                controls.Label.text = label;
            if (DrawerRecipesInitialized && !available)
                foreach (var portrait in controls.Portraits)
                    if (portrait.Caption.text != "UNASSIGNED")
                        portrait.Caption.text = "UNASSIGNED";
        }
    }

    private static string DrawerPrefabName(string objectName)
    {
        const string clone = "(Clone)";
        var name = objectName.Trim();
        while (name.EndsWith(clone, StringComparison.OrdinalIgnoreCase))
            name = name.Substring(0, name.Length - clone.Length).TrimEnd();
        return name;
    }

    private static bool ValidRecipeKey(string? key) => key is { Length: > 0 and <= MaximumRecipeKeyLength } &&
        !key.Any(char.IsControl) && key == DrawerPrefabName(key);

    private static string DrawerCaption(string caption)
    {
        if (caption.StartsWith("Valuable ", StringComparison.OrdinalIgnoreCase))
            caption = caption.Substring("Valuable ".Length).TrimStart(' ', '-', '_');
        return caption.Length <= 36 ? caption : caption.Substring(0, 35) + "…";
    }

    private static bool PopulateDrawerPortrait(DrawerPortrait portrait, string key, ValuableObject source)
    {
        portrait.Caption.text = DrawerCaption(key);
        if (portrait.Model)
            Object.Destroy(portrait.Model!.gameObject);
        var model = Node(portrait.Anchor, "Native valuable thumbnail", Vector3.zero);
        portrait.Model = model;
        model.localRotation = Quaternion.Euler(12f, -22f, 0f);
        var bounds = new Bounds();
        var parts = 0;
        var points = 0;
        var materialProperties = new MaterialPropertyBlock();
        foreach (var original in source.GetComponentsInChildren<Renderer>())
        {
            if (parts == 20)
                break;
            var mesh = original switch
            {
                MeshRenderer => original.GetComponent<MeshFilter>()?.sharedMesh,
                SkinnedMeshRenderer rigged => rigged.sharedMesh,
                _ => null
            };
            if (!mesh || !original.enabled || original.sharedMaterials.Length == 0)
                continue;
            parts++;
            var part = Node(model, "Preview sculpture", Vector3.zero);
            var pose = source.transform.worldToLocalMatrix * original.localToWorldMatrix;
            part.localPosition = pose.GetColumn(3);
            part.localRotation = pose.rotation;
            part.localScale = pose.lossyScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = original.sharedMaterials;
            original.GetPropertyBlock(materialProperties);
            if (!materialProperties.isEmpty)
                renderer.SetPropertyBlock(materialProperties);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var shape = mesh!.bounds;
            foreach (var x in new[] { -1, 1 })
            foreach (var y in new[] { -1, 1 })
            foreach (var z in new[] { -1, 1 })
            {
                var vertex = shape.center + Vector3.Scale(shape.extents, new Vector3(x, y, z));
                var at = portrait.Anchor.InverseTransformPoint(part.TransformPoint(vertex));
                if (points++ == 0)
                    bounds = new Bounds(at, Vector3.zero);
                else
                    bounds.Encapsulate(at);
            }
        }
        if (points == 0)
        {
            Object.Destroy(model.gameObject);
            portrait.Model = null;
            return false;
        }
        var scale = Mathf.Min(0.44f / Mathf.Max(0.001f, bounds.size.x), 0.19f / Mathf.Max(0.001f, bounds.size.y),
            0.20f / Mathf.Max(0.001f, bounds.size.z));
        model.localScale = Vector3.one * scale;
        model.localPosition = -bounds.center * scale;
        portrait.PrefabName = key;
        return true;
    }

    private readonly record struct DrawerChoice(ValuableItem Item, string PrefabName, Vector3 Size);
    private sealed record DrawerControls(BoxCollider Button, Renderer Renderer, TextMeshPro Label, Material Amber, Material Green,
        Material Off, DrawerPortrait[] Portraits);
    private sealed class DrawerPortrait(Transform anchor, TextMeshPro caption)
    {
        internal Transform Anchor { get; } = anchor;
        internal TextMeshPro Caption { get; } = caption;
        internal Transform? Model { get; set; }
        internal string? PrefabName { get; set; }
    }
}
