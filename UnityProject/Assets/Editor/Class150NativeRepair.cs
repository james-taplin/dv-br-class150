using System;
using System.IO;
using System.Linq;
using CCL.Types;
using CCL.Types.Components;
using CCL.Types.Proxies.Controllers;
using CCL.Types.Proxies.Wheels;
using UnityEngine;

// Editor authoring only. Native CCL components resolve stock resources at import;
// no game meshes, materials, audio clips or new runtime assembly are exported.
public static class Class150NativeRepair
{
    public const float WheelsHP = 1500f;
    public const float BodyPrice = 51000f, WheelsPrice = 33750f, MechanicalPrice = 37000f;
    const float NativeAxleY = .5359827876091003f, NativeAxleZ = 1.100000023841858f;

    [Serializable] public class AnchorRecord
    {
        public string car, signal, sourceMesh;
        public Vector3 position, referencePosition;
        public float distanceToReference;
    }
    [Serializable] class AnchorReport { public AnchorRecord[] anchors; public string measurement; }
    static readonly System.Collections.Generic.List<AnchorRecord> Anchors = new System.Collections.Generic.List<AnchorRecord>();

    public static void ConfigureType(CustomCarType type)
    {
        // Prices and wheel HP are the installed DH4 gameplay values (resource
        // TrainCarType_LocoDH4), not claimed real-world Class150 prices. Retain
        // body health/resistance and mechanical HP=500 to bound this repair.
        type.damage.wheelsHP = WheelsHP;
        type.damage.bodyPrice = BodyPrice;
        type.damage.wheelsPrice = WheelsPrice;
        type.damage.mechanicalPowertrainPrice = MechanicalPrice;
        type.OnValidate();
    }

    public static void ConfigureVariant(CustomCarVariant variant, bool backwards)
    {
        // Each car's inner bogie is powered. The outward cab bogie uses exactly
        // the same DH4 resource geometry with unpowered native axle markers.
        variant.FrontBogie = backwards ? BogieType.DH4 : BogieType.Custom;
        variant.RearBogie = backwards ? BogieType.Custom : BogieType.DH4;
    }

    public static void ConfigureExterior(GameObject root, bool backwards, Material placeholder)
    {
        if (!backwards) Anchors.Clear();
        BuildUnpoweredOuterBogie(root, backwards, placeholder);
        var source = root.GetComponentsInChildren<MeshFilter>(true).Single(x =>
            x.name == "LOD0_" + (backwards ? "B" : "A") + "_Undercarriage");
        if (!source.sharedMesh || source.sharedMesh.vertexCount == 0)
            throw new InvalidOperationException("Failure anchors require the measured undercarriage mesh");
        var holder = Child(root.transform, "[failure anchors]", Vector3.zero);
        foreach (var effect in root.GetComponentsInChildren<ExplosionActivationOnSignalProxy>(true))
        {
            bool engine = effect.explosionSignalPortId == "de.IS_BROKEN";
            if (!engine && effect.explosionSignalPortId != "fluidCoupler.IS_BROKEN")
                throw new InvalidOperationException("Unexpected failure effect " + effect.explosionSignalPortId);
            // Measure the nearest actual central underframe vertex to the
            // already-authored engine/transmission audio position. This locates
            // the native effect on model geometry below the floor; it does not
            // assert an exact R5/Voith assembly position absent source labels.
            Vector3 reference = new Vector3(0, engine ? .8f : .75f, engine ? 0 : 2);
            if (backwards) reference = Quaternion.Euler(0, 180, 0) * reference;
            Vector3 measured = source.sharedMesh.vertices.Select(v =>
                root.transform.InverseTransformPoint(source.transform.TransformPoint(v)))
                .Where(v => v.y > .25f && v.y < 1.25f && Mathf.Abs(v.z) < 4)
                .OrderBy(v => (v - reference).sqrMagnitude).First();
            effect.explosionAnchor = Child(holder, engine ? "Engine failure anchor" : "Transmission failure anchor", measured);
            Anchors.Add(new AnchorRecord { car = backwards ? "B" : "A", signal = effect.explosionSignalPortId,
                sourceMesh = source.name, position = measured, referencePosition = reference,
                distanceToReference = Vector3.Distance(reference, measured) });
        }
        if (root.GetComponentsInChildren<ExplosionActivationOnSignalProxy>(true).Length != 2)
            throw new InvalidOperationException("Expected independent engine and transmission failure effects");
    }

    public static void ConfigureAudio(Transform root, bool backwards)
    {
        Audio(root, VanillaAudioSystem.DH4ActiveCooler, "fcAutomaticCooler.COOLING_EFFECT", "", new Vector3(0, .8f, 0), backwards);
        // Native copier sorts donor reader port IDs alphabetically. Keep the
        // donor multiplier .0102564599365 on speed/pitch; do not renormalize it.
        Audio(root, VanillaAudioSystem.DH4TransmissionEngaged, "fluidCoupler.TRANSMISSION_ENGAGED", "traction.WHEEL_SPEED_KMH_EXT_IN", new Vector3(0, .75f, 2), backwards);
        Child(root, "[rain]", new Vector3(0, 3.8f, 0));
    }

    public static void WriteAnchorReport(string output)
    {
        if (Anchors.Count != 4) throw new InvalidOperationException("Four measured failure anchors required");
        File.WriteAllText(Path.Combine(output, "native-failure-anchors.json"), JsonUtility.ToJson(new AnchorReport {
            anchors = Anchors.ToArray(), measurement = "Nearest original undercarriage vertex to retained native engine/transmission audio positions, central below-floor region. Component-exact physical placement is not claimed."
        }, true));
    }

    public static void ValidateVariant(CustomCarVariant variant, bool backwards)
    {
        if (variant.FrontBogie != (backwards ? BogieType.DH4 : BogieType.Custom) ||
            variant.RearBogie != (backwards ? BogieType.Custom : BogieType.DH4))
            throw new InvalidOperationException("Expected native powered inner and DH4-shaped unpowered outer bogie");
        var root = variant.prefab;
        var outer = root.transform.Find(backwards ? "BogieR" : "BogieF");
        var bogie = outer.Find("bogie_car");
        if (!bogie || bogie.Cast<Transform>().Count(x => x.name == "[axle]") != 2 ||
            outer.GetComponentsInChildren<PoweredWheelProxy>(true).Length != 0 ||
            !variant.parentType.useDefaultWheelRotation)
            throw new InvalidOperationException("Outer bogie must use two native unpowered rotating axles");
        if (root.GetComponentsInChildren<ExplosionActivationOnSignalProxy>(true).Any(x => !x.explosionAnchor))
            throw new InvalidOperationException("Native failure anchor missing");
    }

    static void BuildUnpoweredOuterBogie(GameObject root, bool backwards, Material placeholder)
    {
        var outer = root.transform.Find(backwards ? "BogieR" : "BogieF");
        if (!outer || outer.childCount != 0) throw new InvalidOperationException("Expected empty outer bogie marker");
        var bogie = Child(outer, "bogie_car", Vector3.zero);
        var frame = Mesh(Child(bogie, "bogie", Vector3.zero), "dh4_bogie_frame", placeholder);
        var brakes = Mesh(bogie, "dh4_bogie_brakes", placeholder);
        var wheel0 = new Renderer[2]; var wheel1 = new Renderer[2];
        var contacts = Child(bogie, "ContactPoints", Vector3.zero);
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? NativeAxleZ : -NativeAxleZ;
            var axle = Child(bogie, "[axle]", new Vector3(0, NativeAxleY, z));
            string name = "dh4_bogie_wheel_0" + (i + 1);
            wheel0[i] = Mesh(axle, name, placeholder);
            wheel1[i] = Mesh(axle, name + "_LOD1", placeholder);
            Child(contacts, "L" + (i + 1), new Vector3(-.75f, 0, z));
            Child(contacts, "R" + (i + 1), new Vector3(.75f, 0, z));
        }
        var lod1 = Mesh(bogie.Find("bogie"), "dh4_bogie_LOD1", placeholder);
        var lod2 = Mesh(bogie.Find("bogie"), "dh4_bogie_LOD2", placeholder);
        var lod3 = Mesh(bogie.Find("bogie"), "dh4_bogie_LOD3", placeholder);
        var lod4 = Mesh(bogie.Find("bogie"), "dh4_bogie_LOD4", placeholder);
        var group = bogie.gameObject.AddComponent<LODGroup>();
        group.SetLODs(new[] {
            new LOD(.3048425316810608f, new[] { frame, brakes, wheel0[0], wheel0[1] }),
            new LOD(.15418826043605804f, new[] { lod1, brakes, wheel1[0], wheel1[1] }),
            new LOD(.08187419176101685f, new[] { lod2 }),
            new LOD(.03298250213265419f, new[] { lod3 }),
            new LOD(.009719569236040115f, new[] { lod4 })
        });
        // Mesh grabbers bind after authoring, so retain the measured donor LOD
        // bounds rather than recalculating an empty-placeholder bound.
        group.localReferencePoint = new Vector3(0, .6174575090408325f, 0);
        group.size = 3.587094306945801f;
        var collision = root.transform.Find("[colliders]/[bogies]").gameObject.AddComponent<CapsuleCollider>();
        collision.center = new Vector3(0, .5f, outer.localPosition.z);
        collision.direction = 0; collision.radius = .5f; collision.height = 2.3399999141693115f;
        var extra = root.GetComponent<ExtraBrakeRenderers>() ?? root.AddComponent<ExtraBrakeRenderers>();
        extra.Renderers = extra.Renderers.Concat(new[] { brakes }).ToArray();
        // TrainCar.OnCreated's existing useDefaultWheelRotation adds one native
        // WheelRotationViaCode over all Bogie.Axles. An extra rotation proxy here
        // would double the outer wheels' motion, so it is deliberately omitted.
    }

    static Renderer Mesh(Transform parent, string name, Material placeholder)
    {
        var node = Child(parent, name, Vector3.zero).gameObject;
        var filter = node.AddComponent<MeshFilter>();
        var renderer = node.AddComponent<MeshRenderer>(); renderer.sharedMaterial = placeholder;
        var mesh = node.AddComponent<MeshGrabberFilter>(); mesh.Filter = filter; mesh.ReplacementName = name;
        var material = node.AddComponent<MaterialGrabberRenderer>(); material.RenderersToAffect = new Renderer[] { renderer };
        material.Replacements = new[] { new MaterialGrabberRenderer.IndexToName { RendererIndex = 0, ReplacementName = "LocoDH4_Bogie" } };
        material.OnValidate(); return renderer;
    }
    static void Audio(Transform parent, VanillaAudioSystem system, string first, string second, Vector3 position, bool backwards)
    {
        if (backwards) position = Quaternion.Euler(0, 180, 0) * position;
        var copy = Child(parent, system.ToString(), position).gameObject.AddComponent<CopyVanillaAudioSystem>();
        copy.AudioSystem = system; copy.PortId1 = first; copy.PortId2 = second;
        copy.SourcePositions = new Transform[0];
    }
    static Transform Child(Transform parent, string name, Vector3 position)
    {
        var child = new GameObject(name).transform; child.SetParent(parent, false); child.localPosition = position; return child;
    }
}
