using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Składa scenę z modeli wyeksportowanych z Blendera i buduje grę. Menu: Rower.</summary>
public static class Budowa
{
    [Serializable] class Mat { public string nazwa; public float[] kolor; public float gladkosc, metal, emisja; }
    [Serializable] class Punkty { public float[] p; }
    [Serializable] class Start { public string nazwa; public float[] p; public float kat; }
    [Serializable] class Mapa { public Punkty[] trasy; public Start[] starty; public float[] zjazd; public Mat[] materialy; }

    const string Scena = "Assets/Plock.unity";
    static readonly Dictionary<string, Material> mat = new Dictionary<string, Material>();
    static readonly Dictionary<string, (string tex, float skala, float norm)> tekstury = new Dictionary<string, (string, float, float)>
    {
        ["Trawa"] = ("trawa", .45f, 1), ["Asfalt"] = ("asfalt", .5f, .8f), ["Parking"] = ("asfalt", .4f, .8f), ["Ziemia"] = ("ziemia", .4f, 1),
        ["Beton"] = ("beton", .4f, 1), ["Beton_park"] = ("beton", .3f, .8f), ["Chodnik"] = ("beton", .5f, 1), ["Plyta_1"] = ("beton", .6f, 1), ["Plyta_2"] = ("beton", .6f, 1),
        ["Sklejka"] = ("sklejka", .4f, .8f), ["Tynk_krem"] = ("beton", .3f, .6f), ["Tynk_jasny"] = ("beton", .3f, .6f), ["Tynk_szary"] = ("beton", .3f, .6f), ["Dach"] = ("asfalt", .3f, .5f)
    };

    [MenuItem("Rower/Złóż scenę i zbuduj grę")]
    public static void Wszystko()
    {
        Ustawienia(); Importy();
        var mapa = JsonUtility.FromJson<Mapa>(File.ReadAllText("Assets/Modele/mapa.json"));
        Materialy(mapa); ZlozScene(mapa);
        Zbuduj();
    }

    static void Ustawienia()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.companyName = "RowerPlock"; PlayerSettings.productName = "RowerPlock";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.runInBackground = true; PlayerSettings.resizableWindow = true;
        Time.fixedDeltaTime = 0.01f;
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1);
        QualitySettings.shadowDistance = 95; QualitySettings.shadowCascades = 4; QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.antiAliasing = 4; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; QualitySettings.vSyncCount = 1;
        QualitySettings.skinWeights = SkinWeights.FourBones;
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var w = tm.FindProperty("layers");
        w.GetArrayElementAtIndex(8).stringValue = "Rower"; w.GetArrayElementAtIndex(9).stringValue = "Ragdoll"; w.GetArrayElementAtIndex(10).stringValue = "Auta";
        tm.ApplyModifiedPropertiesWithoutUndo();
        Physics.IgnoreLayerCollision(8, 9, true);
        Physics.defaultSolverIterations = 10; Physics.defaultSolverVelocityIterations = 4;
    }

    static void Importy()
    {
        foreach (var s in Directory.GetFiles("Assets/Modele", "*.fbx"))
        {
            var i = (ModelImporter)AssetImporter.GetAtPath(s.Replace('\\', '/'));
            i.globalScale = 1; i.useFileScale = true; i.importAnimation = false; i.importCameras = i.importLights = false;
            i.importNormals = ModelImporterNormals.Import; i.importTangents = ModelImporterTangents.CalculateMikk;
            i.meshCompression = ModelImporterMeshCompression.Off; i.isReadable = true; i.preserveHierarchy = true; i.generateSecondaryUV = false;
            i.animationType = s.Contains("Postac") ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            i.optimizeGameObjects = false; i.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            i.SaveAndReimport();
        }
        foreach (var s in Directory.GetFiles("Assets/Tekstury", "*.png"))
        {
            var i = (TextureImporter)AssetImporter.GetAtPath(s.Replace('\\', '/'));
            i.textureType = s.Contains("_n.") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            i.wrapMode = TextureWrapMode.Repeat; i.mipmapEnabled = true; i.anisoLevel = 8; i.SaveAndReimport();
        }
    }

    static void Materialy(Mapa mapa)
    {
        Directory.CreateDirectory("Assets/Materialy"); mat.Clear();
        foreach (var d in mapa.materialy)
        {
            string sc = $"Assets/Materialy/{d.nazwa}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(sc);
            if (!m) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, sc); }
            m.color = new Color(d.kolor[0], d.kolor[1], d.kolor[2]).gamma;
            m.SetFloat("_Glossiness", Mathf.Clamp(d.gladkosc, 0, .92f)); m.SetFloat("_Metallic", d.metal * .8f); m.enableInstancing = true;
            if (d.emisja > .1f && d.nazwa.StartsWith("Swiatlo")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(d.kolor[0], d.kolor[1], d.kolor[2]) * d.emisja); }
            if (tekstury.TryGetValue(d.nazwa, out var t))
            {
                m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Tekstury/{t.tex}.png"); m.mainTextureScale = Vector2.one * t.skala;
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Tekstury/{t.tex}_n.png")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", t.norm);
                m.color = (new Color(d.kolor[0], d.kolor[1], d.kolor[2]) * 1.45f).gamma;
            }
            EditorUtility.SetDirty(m); mat[d.nazwa] = m;
        }
        AssetDatabase.SaveAssets();
    }

    static GameObject Wstaw(string n, Transform rodzic = null)
    {
        var g = (GameObject)UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Modele/{n}.fbx"), rodzic);
        g.name = n;
        foreach (var r in g.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(x => x && mat.TryGetValue(x.name.Split('.')[0], out var y) ? y : Zastepczy(r, x)).ToArray();
        return g;
    }

    static Material Zastepczy(Renderer r, Material x)
    {
        string n = r.name.ToLowerInvariant();
        string k = n.Contains("guma") ? "Guma_auta" : n.Contains("stal") ? "Stal_ocynk" : null;
        if (k == null) Debug.LogWarning($"[BUDOWA] brak materiału {(x ? x.name : "null")} w {r.name}");
        return k != null ? mat[k] : mat["Beton"];
    }

    static Vector3 W(float[] p, int i = 0) => new Vector3(p[i], p[i + 1], p[i + 2]);

    static void ZlozScene(Mapa mapa)
    {
        var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Światło, niebo, mgła
        var sl = new GameObject("Slonce").AddComponent<Light>();
        sl.type = LightType.Directional; sl.intensity = 1.25f; sl.color = new Color(1, .94f, .84f); sl.shadows = LightShadows.Soft; sl.shadowBias = .03f; sl.shadowNormalBias = .3f;
        sl.transform.rotation = Quaternion.Euler(44, 145, 0);
        var niebo = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(niebo, "Assets/Materialy/Niebo.mat");
        niebo.SetFloat("_AtmosphereThickness", .85f); niebo.SetFloat("_Exposure", 1.15f); niebo.SetColor("_GroundColor", new Color(.45f, .50f, .47f));
        RenderSettings.skybox = niebo; RenderSettings.sun = sl; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.56f, .66f, .80f); RenderSettings.ambientEquatorColor = new Color(.46f, .49f, .50f); RenderSettings.ambientGroundColor = new Color(.24f, .24f, .20f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0022f; RenderSettings.fogColor = new Color(.70f, .79f, .88f);

        // Miasto: kolizje tylko tam, gdzie da się wjechać
        var miasto = Wstaw("Miasto");
        string[] bez = { "Miasto_szyba", "Miasto_rama_okna", "Miasto_biel", "Miasto_akc", "Miasto_drzwi", "Miasto_znak", "Miasto_lampa", "Napis", "Drzewo_korona" };
        foreach (var f in miasto.GetComponentsInChildren<MeshFilter>())
        {
            // Płyta jako jedna bryła: koło nie wpada w fugi
            if (f.name == "Park_plyta") f.gameObject.AddComponent<BoxCollider>();
            else if (!bez.Any(b => f.name.StartsWith(b))) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            GameObjectUtility.SetStaticEditorFlags(f.gameObject, f.name.StartsWith("Drzewo") ? 0 : StaticEditorFlags.BatchingStatic);
        }

        // Rower z fizyką
        var rg = new GameObject("Rower") { layer = 8 };
        rg.AddComponent<Rigidbody>(); var rower = rg.AddComponent<Rower>(); var jez = rg.AddComponent<Jezdziec>();
        var model = Wstaw("Rower", rg.transform); model.name = "Model"; var post = Wstaw("Postac", model.transform);
        foreach (var t in rg.GetComponentsInChildren<Transform>()) t.gameObject.layer = 8;
        foreach (var s in rg.GetComponentsInChildren<SkinnedMeshRenderer>()) { s.updateWhenOffscreen = true; s.quality = SkinQuality.Bone4; }
        foreach (var a in rg.GetComponentsInChildren<Animator>()) UnityEngine.Object.DestroyImmediate(a);
        Transform Cz(string n) => model.GetComponentsInChildren<Transform>().First(x => x.name == n);
        rower.model = model.transform; jez.rower = rower; jez.postac = post.transform; jez.modelRoweru = model.transform;
        jez.ster = Cz("Ster"); jez.koloP = Cz("KoloP"); jez.koloT = Cz("KoloT"); jez.korby = Cz("Korby"); jez.pedalL = Cz("PedalL"); jez.pedalR = Cz("PedalR");
        foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.parent == model.transform || t.name.Contains("Dlon") || t.name == "Miednica")
            Debug.Log($"[BUDOWA] {t.name} poz={t.position:0.000} rot={t.eulerAngles:0} skala={t.lossyScale:0.00}");

        // Kamera, dźwięk, zasady gry
        var kg = new GameObject("Kamera") { tag = "MainCamera" };
        var kam = kg.AddComponent<Camera>(); kam.farClipPlane = 900; kam.nearClipPlane = .08f; kam.allowHDR = true;
        kg.AddComponent<AudioListener>(); var k = kg.AddComponent<Kamera>(); k.rower = rower; k.jezdziec = jez;
        var dz = new GameObject("Dzwiek"); var au = dz.AddComponent<AudioSource>(); au.playOnAwake = false; au.loop = true; dz.AddComponent<Dzwiek>().rower = rower;
        var gra = new GameObject("Gra").AddComponent<Gra>();
        gra.rower = rower; gra.jezdziec = jez; gra.kamera = k;
        gra.nazwyStartow = mapa.starty.Select(s => s.nazwa).ToArray(); gra.starty = mapa.starty.Select(s => W(s.p)).ToArray(); gra.katy = mapa.starty.Select(s => s.kat).ToArray();
        gra.zjazd = Enumerable.Range(0, mapa.zjazd.Length / 3).Select(i => W(mapa.zjazd, 3 * i)).ToArray();
        rg.transform.position = gra.starty[1];

        // Ruch uliczny i auta zaparkowane
        string[] typy = { "hatchback", "sedan", "kombi", "autobus" }; var los = new System.Random(5); int lak = 0;
        for (int t = 0; t < mapa.trasy.Length; t++)
        {
            var p = mapa.trasy[t].p; var tr = Enumerable.Range(0, p.Length / 3).Select(i => W(p, 3 * i)).ToArray();
            float dl = 0; for (int i = 1; i < tr.Length; i++) dl += Vector3.Distance(tr[i - 1], tr[i]);
            int ile = t == 0 ? 5 : 4;
            for (int i = 0; i < ile; i++)
            {
                string typ = t % 2 == 1 && i == 1 ? "autobus" : typy[los.Next(3)];
                var a = Auto(typ, lak++); var ruch = a.AddComponent<Ruch>();
                ruch.trasa = tr; ruch.start = dl * i / ile + (float)los.NextDouble() * 12; ruch.predkosc = t == 0 ? 6.5f : 12f;
                ruch.promien = typ == "autobus" ? .48f : .31f; ruch.dlugosc = typ == "autobus" ? 12 : 4.3f; ruch.gracz = rg.transform;
                ruch.kola = a.GetComponentsInChildren<Transform>().Where(x => x.name.StartsWith("Kolo_") && x.name.Length <= 6).ToArray();
            }
        }
        for (int i = 0; i < 20; i++)
        {
            float y = 14.15f - 2.7f * i; if ((y < 9 && y > 1) || y < -36 || los.Next(5) == 0) continue;
            var a = Auto(typy[los.Next(3)], lak++);
            a.transform.SetPositionAndRotation(new Vector3(5.2f, -.05f, -y), Quaternion.Euler(0, los.Next(2) == 0 ? 90 : -90, 0)); a.GetComponent<Rigidbody>().isKinematic = true;
        }
        EditorSceneManager.SaveScene(sc, Scena);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scena, true) };
    }

    static GameObject Auto(string typ, int nr)
    {
        var a = new GameObject("Auto_" + typ); var m = Wstaw("Auto_" + typ, a.transform);
        foreach (var r in m.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(x => x.name.StartsWith("Lakier") ? mat[$"Lakier_{nr % 6}"] : x).ToArray();
        a.AddComponent<Rigidbody>().isKinematic = true; bool bus = typ == "autobus"; float dl = bus ? 12 : 4.3f;
        var b = a.AddComponent<BoxCollider>(); b.center = new Vector3(0, bus ? 1.6f : .62f, 0); b.size = new Vector3(bus ? 2.5f : 1.78f, bus ? 2.6f : .75f, dl);
        if (!bus) { var g = a.AddComponent<BoxCollider>(); g.center = new Vector3(0, 1.2f, -.45f); g.size = new Vector3(1.4f, .5f, 2.1f); }
        foreach (var t in a.GetComponentsInChildren<Transform>()) t.gameObject.layer = 10;
        return a;
    }

    static void Zbuduj()
    {
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scena }, locationPathName = "Gra/RowerPlock.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        Debug.Log($"[BUDOWA] wynik={r.summary.result} bledy={r.summary.totalErrors} czas={r.summary.totalTime.TotalSeconds:0}s");
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }
}
