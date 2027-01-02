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
    [Serializable] class Osiedle { public float[] przesuniecie; public Start[] starty, startyMiasta; public Punkty[] trasy; public Jezdziec.OpisPojazdu[] pojazdy; public OpisAuta[] auta; public DaneOsiedla.Boisko[] boiska; }
    [Serializable] class OpisAuta { public string nazwa; public float l, w, h, r, kx; public float[] osie; }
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
        var osiedle = JsonUtility.FromJson<Osiedle>(File.ReadAllText("Assets/Modele/osiedle.json"));
        Materialy(mapa); MaterialyOsiedla(); siatki = Siatki.Wczytaj("Assets/Modele/osiedle.bytes"); ZlozScene(mapa, osiedle);
        Zbuduj();
    }

    /// <summary>Wersja do przeglądarki z gotowej sceny; pliki trafiają do WebGL/.</summary>
    [MenuItem("Rower/Zbuduj wersję do przeglądarki")]
    public static void Przegladarka()
    {
        Ustawienia(); PlayerSettings.WebGL.template = "PROJECT:Osiedle";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip; PlayerSettings.WebGL.decompressionFallback = true;   // GitHub Pages nie wysyła nagłówka Content-Encoding
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly; PlayerSettings.WebGL.dataCaching = true; PlayerSettings.WebGL.nameFilesAsHashes = false;
        // Bez kaskad cienie liczą się od razu przy rysowaniu; z kaskadami cały świat rysuje się dodatkowy raz do bufora głębi
        foreach (var poziom in new[] { UnityEngine.Rendering.GraphicsTier.Tier1, UnityEngine.Rendering.GraphicsTier.Tier2, UnityEngine.Rendering.GraphicsTier.Tier3 })
        {
            var u = UnityEditor.Rendering.EditorGraphicsSettings.GetTierSettings(UnityEditor.Build.NamedBuildTarget.WebGL, poziom); u.cascadedShadowMaps = false;
            UnityEditor.Rendering.EditorGraphicsSettings.SetTierSettings(UnityEditor.Build.NamedBuildTarget.WebGL, poziom, u);
        }
        PlayerSettings.gpuSkinning = true;                 // siatkę postaci zgina karta graficzna, zamiast dostawać ją co klatkę od procesora
        PlayerSettings.WebGL.initialMemorySize = 512; PlayerSettings.WebGL.maximumMemorySize = 2048;
        Zbuduj("WebGL", BuildTarget.WebGL);
    }

    static Dictionary<string, Mesh> siatki;

    static void Ustawienia()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.companyName = "RowerPlock"; PlayerSettings.productName = "RowerPlock";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.runInBackground = true; PlayerSettings.resizableWindow = true;
        Time.fixedDeltaTime = Rower.KrokFizyki; PlayerSettings.bakeCollisionMeshes = true;
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1);
        QualitySettings.shadowDistance = 95; QualitySettings.shadowCascades = 4; QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.antiAliasing = 4; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; QualitySettings.vSyncCount = 1;
        QualitySettings.skinWeights = SkinWeights.FourBones;
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var w = tm.FindProperty("layers");
        w.GetArrayElementAtIndex(8).stringValue = "Rower"; w.GetArrayElementAtIndex(9).stringValue = "Ragdoll"; w.GetArrayElementAtIndex(10).stringValue = "Auta"; w.GetArrayElementAtIndex(11).stringValue = "Pilki"; w.GetArrayElementAtIndex(12).stringValue = "Kamienie"; w.GetArrayElementAtIndex(14).stringValue = "Szyby";
        tm.ApplyModifiedPropertiesWithoutUndo();
        Physics.IgnoreLayerCollision(8, 9, true); Physics.IgnoreLayerCollision(8, 12, true); for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(14, i, true);      // szyby służą tylko do sprawdzania trafień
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
            i.animationType = s.Contains("Chlopiec") || s.Contains("Dziewczyna") ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            i.optimizeGameObjects = false; i.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            i.SaveAndReimport();
        }
        foreach (var s in Directory.GetFiles("Assets/Tekstury", "*.png"))
        {
            var i = (TextureImporter)AssetImporter.GetAtPath(s.Replace('\\', '/'));
            i.textureType = s.Contains("_n.") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            i.wrapMode = TextureWrapMode.Repeat; i.mipmapEnabled = true; i.anisoLevel = 4; i.SaveAndReimport();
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

    /// <summary>Materiały osiedla: kolor siedzi w wierzchołkach, tekstura dodaje tylko fakturę.</summary>
    static void MaterialyOsiedla()
    {
        var lista = new (string nazwa, string tex, float skala, float gladkosc, float metal, float plamy)[]
        {
            ("Asfalt", "jezdnia", .5f, .15f, 0, 0), ("Kostka", "kostka", .5f, .15f, 0, 0), ("Plyty", "plyty", .5f, .15f, 0, 0), ("Trawa", "trawnik", .45f, .05f, 0, 1), ("Ziemia", "ziemia", .4f, .05f, 0, 0),
            ("Tartan", "jezdnia", .6f, .1f, 0, 0), ("Beton", "beton", .4f, .15f, 0, 0), ("Farba", "jezdnia", .6f, .2f, 0, 0), ("Elewacja", "tynk", .7f, .08f, 0, 0), ("Szyba", null, 1, .93f, .1f, 0), ("Dach", "jezdnia", .3f, .1f, 0, 0),
            ("Dachowka", "dachowka", .5f, .2f, 0, 0), ("Drzwi", null, 1, .5f, 0, 0), ("Metal", null, 1, .5f, .5f, 0), ("Lampa", null, 1, .5f, 0, 0), ("Lakier", null, 1, .75f, .15f, 0), ("Drewno", "sklejka", .6f, .2f, 0, 0),
            ("Zywoplot", "zywoplot", .8f, .05f, 0, 0), ("Kora", "kora", .9f, .05f, 0, 0), ("Pojazd", null, 1, .6f, .1f, 0), ("Tab_niebieska", null, 1, .5f, 0, 0), ("Tab_biala", null, 1, .5f, 0, 0), ("Tab_zielona", null, 1, .5f, 0, 0)
        };
        foreach (var d in lista)
        {
            var m = NowyMaterial("O_" + d.nazwa, "Rower/Kolor"); m.SetFloat("_Skala", d.skala); m.SetFloat("_Glossiness", d.gladkosc); m.SetFloat("_Metallic", d.metal); m.SetFloat("_Plamy", d.plamy);
            m.mainTexture = d.tex == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Tekstury/{d.tex}.png"); m.color = d.tex == null ? Color.white : Wyrownanie(d.tex);
            m.SetTexture("_Normalna", d.tex == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Tekstury/{d.tex}_n.png")); m.SetFloat("_Sila", d.tex == "asfalt" ? .6f : 1);
        }
        mat["O_Trawa"].color = (new Color(.108f, .142f, .046f) * mat["O_Trawa"].color.linear).gamma;        // siatka trawnika ma białe wierzchołki
        mat["O_Plyty"].color *= .88f; mat["O_Plyty"].SetFloat("_Sila", 1.3f); mat["O_Kostka"].SetFloat("_Sila", 1.4f); mat["O_Elewacja"].SetFloat("_Sila", 1.4f); mat["O_Elewacja"].SetFloat("_Zacieki", 1);
        mat["O_Tab_niebieska"].color = new Color(.05f, .22f, .55f); mat["O_Tab_biala"].color = new Color(.93f, .93f, .90f); mat["O_Tab_zielona"].color = new Color(.05f, .50f, .25f);
        foreach (var (n, tex) in new[] { ("O_Liscie", "lisc"), ("O_Igly", "igly") })
        {
            // Alfa zachowuje pokrycie na dalekich mipmapach, inaczej korony rzedną z odległością
            var i = (TextureImporter)AssetImporter.GetAtPath($"Assets/Tekstury/{tex}.png"); i.alphaIsTransparency = true; i.mipMapsPreserveCoverage = true; i.alphaTestReferenceValue = .4f; i.wrapMode = TextureWrapMode.Clamp; i.SaveAndReimport();
            NowyMaterial(n, "Rower/Liscie").mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Tekstury/{tex}.png");
        }
        foreach (var n in new[] { "Chlopiec", "Dziewczyna" }) foreach (var c in new[] { "cialo", "glowa", "mundur", "ratownik" })
        {
            var m = NowyMaterial($"{n}_{c}", "Rower/Postac"); m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Tekstury/{n}_{c}.png"); m.SetTexture("_Normalna", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Tekstury/{n}_{(c == "glowa" ? c : "cialo")}_n.png")); m.SetFloat("_Skora", c == "glowa" ? 1 : 0);
        }
        NowyMaterial("Kask", "Standard").color = new Color(.07f, .075f, .085f); mat["Kask"].SetFloat("_Glossiness", .62f);
        NowyMaterial("O_Zdzbla", "Rower/Zdzbla"); NowyMaterial("O_Auto", "Rower/Auto"); NowyMaterial("Ekran", "Rower/Ekran"); NowyMaterial("Kanal", "Rower/Kanal"); NowyMaterial("Klatka", "Rower/Klatka"); NowyMaterial("SzybaAuta", "Rower/SzybaAuta"); NowyMaterial("Swiecaca", "Rower/Kolor").SetFloat("_Glossiness", .4f); NowyMaterial("Duch", "Rower/Duch"); NowyMaterial("Cienie", "Rower/Cienie"); NowyMaterial("Iskry", "Rower/Iskry").SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Tekstury/chmury.png"));
        mat["O_Zdzbla"].SetColor("_Dol", new Color(.25f, .29f, .12f)); mat["O_Zdzbla"].SetColor("_Gora", new Color(.50f, .55f, .27f)); NowyMaterial("Kogut", "Rower/Kolor").SetFloat("_Glossiness", .7f); AssetDatabase.SaveAssets();
    }

    static Material NowyMaterial(string n, string shader)
    {
        string sc = $"Assets/Materialy/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(sc);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, sc); }
        m.shader = Shader.Find(shader); m.enableInstancing = true; EditorUtility.SetDirty(m); return mat[n] = m;
    }

    /// <summary>Mnożnik, po którym średnia tekstury jest biała i nie przyciemnia koloru z ortofotomapy.</summary>
    static Color Wyrownanie(string tex)
    {
        var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes($"Assets/Tekstury/{tex}.png")); var s = Vector4.zero; var p = t.GetPixels();
        foreach (var c in p) s += (Vector4)c.linear; s /= p.Length; UnityEngine.Object.DestroyImmediate(t);
        return new Color(1 / s.x, 1 / s.y, 1 / s.z).gamma;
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

    // Cała scena jest ciemniejsza o ten mnożnik, a krzywa filmowa w Ekran.shader przywraca jasność bez przepaleń
    const float Swiatlo = .62f;
    static Color Ciemniej(float r, float g, float b) => (new Color(r, g, b).linear * Swiatlo).gamma;

    static void ZlozScene(Mapa mapa, Osiedle os)
    {
        var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Światło, niebo, mgła
        var sl = new GameObject("Slonce").AddComponent<Light>();
        sl.type = LightType.Directional; sl.intensity = 1.35f * Swiatlo; sl.color = new Color(1, .93f, .80f); sl.shadows = LightShadows.Soft; sl.shadowBias = .03f; sl.shadowNormalBias = .3f;
        sl.transform.rotation = Quaternion.Euler(44, 145, 0);
        var niebo = NowyMaterial("Niebo", "Rower/Niebo"); niebo.SetTexture("_Chmury", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Tekstury/chmury.png"));
        RenderSettings.skybox = niebo; RenderSettings.sun = sl; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Ciemniej(.56f, .65f, .78f); RenderSettings.ambientEquatorColor = Ciemniej(.44f, .47f, .48f); RenderSettings.ambientGroundColor = Ciemniej(.25f, .24f, .20f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0022f; RenderSettings.fogColor = Ciemniej(.72f, .79f, .86f);

        // Osiedle z ortofotomapy: osobno siatki widoczne i kolizje
        var przes = W(os.przesuniecie); var osiedle = new GameObject("Osiedle");
        string[] bezCienia = { "Trawa", "Asfalt", "Kostka", "Plyty", "Farba", "Ziemia", "Tartan", "Szyba", "Drzwi" };
        foreach (var kv in siatki)
        {
            string typ = kv.Key.Split('_')[0];
            if (typ == "Drzewo" || typ == "Auto" || os.pojazdy.Any(p => p.nazwa == typ)) continue;
            var g = new GameObject(kv.Key); g.transform.SetParent(osiedle.transform); g.isStatic = true; GameObjectUtility.SetStaticEditorFlags(g, 0);
            if (typ == "K") { g.AddComponent<MeshCollider>().sharedMesh = kv.Value; continue; }
            if (typ == "Szyba") { var sz = new GameObject("Szyby_trafienia") { layer = 14 }; sz.transform.SetParent(g.transform); sz.AddComponent<MeshCollider>().sharedMesh = kv.Value; }
            if (Laczenie.Laczony(typ)) { if (g.transform.childCount == 0) UnityEngine.Object.DestroyImmediate(g); continue; }
            g.AddComponent<MeshFilter>().sharedMesh = kv.Value; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat["O_" + typ];
            r.shadowCastingMode = bezCienia.Contains(typ) ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
        }
        Laczenie.Zloz(siatki, mat, NowyMaterial("O_Osiedle", "Rower/Osiedle"), osiedle.transform, bezCienia);

        // Skatepark i góra ze starej mapy; jej drzewa zamieniamy na nowe
        var miasto = Wstaw("Miasto"); miasto.name = "Skatepark"; miasto.transform.position = przes; var gora = new List<float>(); var losD = new System.Random(11);
        foreach (var f in miasto.GetComponentsInChildren<MeshFilter>())
        {
            bool drzewo = f.name.StartsWith("Drzewo_pien"); var b = f.GetComponent<Renderer>().bounds;
            if (drzewo && b.center.z - przes.z > 255) gora.AddRange(new[] { b.center.x, b.min.y, b.center.z, 1.9f + 1.6f * (float)losD.NextDouble(), new[] { 0, 1, 2, 3, 3 }[losD.Next(5)], 178 + losD.Next(30), 188 + losD.Next(25), 130 + losD.Next(40) });
            bool zostaje = f.name.StartsWith("Park_") || f.name.StartsWith("Gora_") || f.name.StartsWith("Droga_gora") || f.name.StartsWith("Napis") && !f.name.Contains("browki") && !f.name.Contains("brówki");
            if (!zostaje) { UnityEngine.Object.DestroyImmediate(f.gameObject); continue; }
            // Płyta jako jedna bryła: koło nie wpada w fugi
            if (f.name == "Park_plyta") f.gameObject.AddComponent<BoxCollider>();
            else if (!f.name.StartsWith("Napis")) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            GameObjectUtility.SetStaticEditorFlags(f.gameObject, StaticEditorFlags.BatchingStatic);
        }

        // Rower z fizyką
        var rg = new GameObject("Rower") { layer = 8 };
        rg.AddComponent<Rigidbody>(); var rower = rg.AddComponent<Rower>(); var jez = rg.AddComponent<Jezdziec>();
        var model = Wstaw("Rower", rg.transform); model.name = "Model"; var postacie = new[] { "Chlopiec", "Dziewczyna" }.Select(n => Wstaw(n, model.transform)).ToArray();
        foreach (var t in rg.GetComponentsInChildren<Transform>()) t.gameObject.layer = 8;
        foreach (var s in rg.GetComponentsInChildren<SkinnedMeshRenderer>()) { s.updateWhenOffscreen = true; s.quality = SkinQuality.Bone4; }
        foreach (var a in rg.GetComponentsInChildren<Animator>()) UnityEngine.Object.DestroyImmediate(a);
        Transform Cz(string n) => model.GetComponentsInChildren<Transform>().First(x => x.name == n);
        rower.model = model.transform; jez.rower = rower; jez.postacie = postacie.Select(x => x.transform).ToArray(); jez.modelRoweru = model.transform;
        jez.ster = Cz("Ster"); jez.koloP = Cz("KoloP"); jez.koloT = Cz("KoloT"); jez.korby = Cz("Korby"); jez.pedalL = Cz("PedalL"); jez.pedalR = Cz("PedalR");
        foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.parent == model.transform || t.name.Contains("Dlon") || t.name == "Miednica")
            Debug.Log($"[BUDOWA] {t.name} poz={t.position:0.000} rot={t.eulerAngles:0} skala={t.lossyScale:0.00}");

        // Widoczne części każdego pojazdu w osobnym węźle, włączany jest jeden
        var czesci = new List<Transform>(); foreach (Transform t in model.transform) if (postacie.All(x => x.transform != t)) czesci.Add(t);
        Transform Zestaw(string n) { var z = new GameObject(n) { layer = 8 }.transform; z.SetParent(model.transform, false); return z; }
        var zestawy = new List<Transform> { Zestaw("Zestaw_Rower") }; foreach (var t in czesci) t.SetParent(zestawy[0], true);
        foreach (var o in os.pojazdy)
        {
            var z = Zestaw("Zestaw_" + o.nazwa); zestawy.Add(z);
            foreach (var (n, poz) in new[] { ("Rama", null), ("Ster", o.ster), ("KoloP", o.koloP), ("KoloT", o.koloT) })
            {
                if (!siatki.TryGetValue($"{o.nazwa}_{n}", out var siatka)) continue;
                var g = new GameObject(n) { layer = 8 }; g.transform.SetParent(z, false); if (poz != null && poz.Length == 3) g.transform.localPosition = W(poz);
                g.AddComponent<MeshFilter>().sharedMesh = siatka; g.AddComponent<MeshRenderer>().sharedMaterial = mat["O_Pojazd"];
            }
        }
        jez.zestawy = zestawy.ToArray(); jez.opisy = os.pojazdy;

        // Wzór innego gracza: ta sama postać i pojazdy, ale bez fizyki
        var wzor = UnityEngine.Object.Instantiate(rg); wzor.name = "Wzor_gracza"; var zdalny = wzor.AddComponent<Zdalny>(); wzor.GetComponent<Jezdziec>().rower = zdalny;
        UnityEngine.Object.DestroyImmediate(wzor.GetComponent<Rower>()); UnityEngine.Object.DestroyImmediate(wzor.GetComponent<Rigidbody>()); wzor.SetActive(false);

        // Drzewa, trawa i tabliczki
        var ot = new GameObject("Otoczenie"); var oto = ot.AddComponent<Otoczenie>(); oto.gracz = rower; oto.bezTrawy = miasto.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Park_")).Select(r => r.bounds).ToArray();
        oto.json = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Modele/osiedle.json"); oto.maska = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Modele/maska_trawy.bytes");
        Mesh Sd(string g, string c, int l) => siatki.TryGetValue($"Drzewo_{g}_{c}_{l}", out var x) ? x : null; string[] gatunki = { "lipa", "klon", "brzoza", "swierk", "krzew" };
        var las = ot.AddComponent<Las>(); las.lisc = gatunki.SelectMany(g => Enumerable.Range(0, 3).Select(l => Sd(g, "lisc", l))).ToArray(); las.pien = gatunki.SelectMany(g => Enumerable.Range(0, 3).Select(l => Sd(g, "pien", l))).ToArray();
        las.liscie = mat["O_Liscie"]; las.igly = mat["O_Igly"]; las.kora = mat["O_Kora"]; las.dodatkowe = gora.ToArray();
        var kepka = Siatki.Kepka(); Siatki.Dodaj(kepka); var tr0 = ot.AddComponent<Trawnik>(); tr0.kepka = kepka; tr0.material = mat["O_Zdzbla"]; var kw = Siatki.Kwiaty(); Siatki.Dodaj(kw); tr0.kwiaty = kw;
        var nap = ot.AddComponent<Napisy>(); nap.niebieski = mat["O_Tab_niebieska"]; nap.bialy = mat["O_Tab_biala"]; nap.zielony = mat["O_Tab_zielona"]; nap.shader = Shader.Find("Rower/Napis"); nap.plyta = BialySzescian();

        siedzacy.Clear(); foreach (var n in new[] { "Chlopiec", "Dziewczyna" }) foreach (bool ster in new[] { true, false }) siedzacy[(n, ster)] = Siedzacy(n, ster);
        // Zaparkowane auta, piłki i kamienie
        var osobowe = os.auta.Where(a => a.nazwa != "autobus").ToArray(); var pk = ot.AddComponent<Parking>(); pk.material = mat["O_Auto"]; pk.modele = osobowe.SelectMany(a => Enumerable.Range(0, 3).Select(l => siatki[$"Auto_{a.nazwa}_{l}"])).ToArray();
        Mesh Nowa(Mesh m) { Siatki.Dodaj(m); return m; }
        var boiska = new GameObject("Boiska").AddComponent<Boiska>(); boiska.material = mat["O_Auto"]; boiska.siatkaNoga = Nowa(Siatki.Pilka(false)); boiska.siatkaKosz = Nowa(Siatki.Pilka(true));
        var kamienie = new GameObject("Kamienie").AddComponent<Kamienie>(); kamienie.material = mat["O_Auto"]; kamienie.siatka = Nowa(Siatki.Kamien());

        // Gracz na piechotę
        var pg = new GameObject("Pieszy") { layer = 8 }; pg.AddComponent<CharacterController>(); var pieszy = pg.AddComponent<Pieszy>(); pieszy.rower = rower; pieszy.jezdziec = jez; pieszy.boiska = boiska; pieszy.kamienie = kamienie; pieszy.parking = pk;
        // Auta do prowadzenia przez gracza: po jednym z każdego typu
        pieszy.samochody = osobowe.Select((o, i) =>
        {
            var a = Auto(o, 0); a.name = "Samochod_" + o.nazwa; a.SetActive(false); var s = a.AddComponent<Samochod>(); s.typ = i; s.promien = o.r; s.dlugosc = o.l; s.szerokosc = o.w; s.nadwozie = a.transform.Find("Nadwozie"); s.kola = a.GetComponentsInChildren<Transform>(true).Where(x => x.name == "Kolo").ToArray();
            s.kierowcy = new[] { "Chlopiec", "Dziewczyna" }.Select(n => Posadz(s.nadwozie, o, n, true, 0, -1)).ToArray(); foreach (var k0 in s.kierowcy) k0.SetActive(false); return s;
        }).ToArray();

        // Kamera, dźwięk, zasady gry
        var kg = new GameObject("Kamera") { tag = "MainCamera" };
        var kam = kg.AddComponent<Camera>(); kam.farClipPlane = 900; kam.nearClipPlane = .08f; kam.allowHDR = false;
        var eg = new GameObject("Ekran"); var ek = eg.AddComponent<Camera>(); ek.clearFlags = CameraClearFlags.SolidColor; ek.backgroundColor = Color.black; ek.cullingMask = 0; ek.depth = 10; ek.allowMSAA = ek.allowHDR = false;
        var ekran = eg.AddComponent<Ekran>(); ekran.swiat = kam; ekran.material = mat["Ekran"]; ekran.cienie = mat["Cienie"]; ekran.slonce = sl;
        kg.AddComponent<AudioListener>(); var k = kg.AddComponent<Kamera>(); k.rower = rower; k.jezdziec = jez; k.pieszy = pieszy;
        new GameObject("Dzwiek").AddComponent<Dzwiek>().rower = rower;
        var gra = new GameObject("Gra").AddComponent<Gra>();
        gra.rower = rower; gra.jezdziec = jez; gra.kamera = k; gra.pieszy = pieszy; gra.boiska = boiska; pieszy.gra = gra; foreach (var s in pieszy.samochody) { s.gra = gra; s.kamera = k; s.parking = pk; }
        var siec = new GameObject("Siec").AddComponent<Siec>(); siec.rower = rower; siec.wzor = zdalny; siec.pieszy = pieszy; siec.boiska = boiska; siec.kamienie = kamienie; gra.siec = siec; gra.jakosc = ot.AddComponent<Jakosc>(); gra.przesuniecie = przes;
        // Życie na osiedlu: wyzwania, kapsle, przechodnie i gołębie
        var zycie = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Modele/zycie.json"); var zg = new GameObject("Zycie"); NowyMaterial("Znacznik", "Rower/Znacznik");
        var wyz = zg.AddComponent<Wyzwania>(); wyz.rower = rower; wyz.gra = gra; wyz.json = zycie; wyz.material = mat["Znacznik"]; gra.wyzwania = wyz;
        var kap = zg.AddComponent<Kapsle>(); kap.rower = rower; kap.pieszy = pieszy; kap.gra = gra; kap.json = zycie; kap.siatka = Nowa(Siatki.Kapsel()); kap.material = mat["O_Auto"]; gra.kapsle = kap;
        var gol = zg.AddComponent<Golebie>(); gol.rower = rower; gol.pieszy = pieszy; gol.json = zycie; gol.tulow = Nowa(Siatki.Golab()); gol.skrzydlo = Nowa(Siatki.Skrzydlo()); gol.material = mat["O_Auto"];
        var czl = new GameObject("Wzor_przechodnia"); var przechodzien = czl.AddComponent<Przechodzien>(); var jp = czl.AddComponent<Jezdziec>(); jp.rower = przechodzien; jp.postacie = new[] { "Chlopiec", "Dziewczyna" }.Select(n => Wstaw(n + "_przechodzien", czl.transform).transform).ToArray();
        foreach (var a in czl.GetComponentsInChildren<Animator>()) UnityEngine.Object.DestroyImmediate(a); czl.SetActive(false);
        var prz = zg.AddComponent<Przechodnie>(); prz.rower = rower; prz.pieszy = pieszy; prz.json = zycie; prz.wzor = przechodzien; prz.telefon = Nowa(Siatki.Telefon()); prz.material = mat["O_Auto"];
        var nie = zg.AddComponent<Niespodzianki>(); nie.kupa = Nowa(Siatki.Kupa()); nie.kretowisko = Nowa(Siatki.Kretowisko()); nie.material = mat["O_Auto"]; nie.json = zycie; nie.rower = rower; nie.pieszy = pieszy; nie.gra = gra; gra.niespodzianki = nie;
        var pet = new GameObject("Petardy"); pet.AddComponent<MeshFilter>(); var rp = pet.AddComponent<MeshRenderer>(); rp.sharedMaterial = mat["Iskry"]; rp.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rp.receiveShadows = false;
        var petardy = pet.AddComponent<Petardy>(); petardy.siatka = Nowa(Siatki.Petarda()); petardy.material = mat["O_Auto"]; petardy.iskry = mat["Iskry"]; petardy.gra = gra; petardy.rower = rower; petardy.pieszy = pieszy; petardy.przechodnie = prz; petardy.golebie = gol; petardy.kamienie = kamienie; petardy.parking = pk; pieszy.petardy = petardy;
        // Policja: radiowóz i dwoje policjantów
        var opisR = os.auta.First(a => a.nazwa == "kombi"); var rw = Auto(opisR, 0); rw.name = "Radiowoz"; var radiowoz = rw.AddComponent<Radiowoz>(); radiowoz.napisy = Shader.Find("Rower/Napis"); radiowoz.promien = opisR.r; radiowoz.dlugosc = opisR.l; radiowoz.rozstaw = opisR.osie[0] - opisR.osie[1];
        radiowoz.nadwozie = rw.transform.Find("Nadwozie"); radiowoz.kola = rw.GetComponentsInChildren<Transform>().Where(x => x.name == "Kolo").ToArray();
        GameObject Dodatek(string n, Mesh m, string mt, Transform rodzic, Vector3 p) { var g = new GameObject(n) { layer = rodzic.gameObject.layer }; g.transform.SetParent(rodzic, false); g.transform.localPosition = p; g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat[mt]; return g; }
        // Oznakowanie: szeroki niebieski pas z odblaskowymi brzegami
        foreach (var (y0, y1, kp) in new[] { (.53f, .565f, new Color32(206, 222, 40, 200)), (.565f, .84f, new Color32(20, 62, 176, 150)), (.84f, .875f, new Color32(206, 222, 40, 200)) }) Dodatek("Pas", Nowa(Siatki.Pas(siatki["Auto_kombi_jazda"], y0, y1, -2.15f, 1.45f, kp)), "O_Auto", radiowoz.nadwozie, Vector3.zero);
        var gr = siatki["Auto_kombi_jazda"].bounds; Dodatek("Osprzet", Nowa(Siatki.Osprzet(opisR.h, gr.max.z, gr.min.z)), "O_Auto", radiowoz.nadwozie, Vector3.zero); Dodatek("Belka", Nowa(Siatki.Belka()), "O_Auto", radiowoz.nadwozie, new Vector3(0, opisR.h - .03f, -.15f));
        radiowoz.ludzie = new[] { Posadz(radiowoz.nadwozie, opisR, "Chlopiec", true, 0, -1, true), Posadz(radiowoz.nadwozie, opisR, "Dziewczyna", false, 0, 1, true) };
        var klosz = Nowa(Siatki.Klosz()); radiowoz.lampy = new[] { -1, 1 }.Select(z => Dodatek("Kogut", klosz, "Kogut", radiowoz.nadwozie, new Vector3(z * .34f, opisR.h + .02f, -.15f)).GetComponent<Renderer>()).ToArray();
        // Małe lampy w kracie i niebieska poświata na ziemi i ścianach
        radiowoz.lampy = radiowoz.lampy.Concat(new[] { -1, 1 }.Select(z => { var l = Dodatek("Kogut", klosz, "Kogut", radiowoz.nadwozie, new Vector3(z * .2f, .55f, gr.max.z + .07f)); l.transform.localScale = new Vector3(.55f, .5f, .55f); l.transform.localRotation = Quaternion.Euler(90, 0, 0); return l.GetComponent<Renderer>(); })).ToArray();
        radiowoz.swiatla = new[] { -1, 1 }.Select(z => { var l = new GameObject("Blysk").AddComponent<Light>(); l.transform.SetParent(radiowoz.nadwozie, false); l.transform.localPosition = new Vector3(z * .9f, opisR.h + .4f, -.15f); l.type = LightType.Point; l.color = new Color(.15f, .35f, 1); l.range = 15; l.intensity = .8f; l.shadows = LightShadows.None; l.enabled = false; return l; }).ToArray();
        var policja = new GameObject("Policja").AddComponent<Policja>(); var czapka = Nowa(Siatki.Czapka());
        policja.ludzie = new[] { 0, 1 }.Select(i =>
        {
            var g = new GameObject("Policjant" + i) { layer = 8 }; g.transform.SetParent(policja.transform); g.AddComponent<CharacterController>(); var pol = g.AddComponent<Policjant>(); var jz = g.AddComponent<Jezdziec>(); jz.rower = pol; jz.postacie = new[] { "Chlopiec", "Dziewczyna" }.Select(n => Wstaw(n + "_przechodzien", g.transform).transform).ToArray();
            foreach (var a in g.GetComponentsInChildren<Animator>()) UnityEngine.Object.DestroyImmediate(a);
            // Czapka na czubku głowy; rozmiar głowy mierzony z wierzchołków
            foreach (var po in jz.postacie)
            {
                var sm = po.GetComponentInChildren<SkinnedMeshRenderer>(true); var si = new Mesh(); sm.BakeMesh(si, true); var wsp = si.vertices.Select(x => sm.transform.TransformPoint(x)).ToArray(); float czubek = wsp.Max(x => x.y);
                var b = new Bounds(wsp.First(x => x.y > czubek - .12f), Vector3.zero); foreach (var x in wsp) if (x.y > czubek - .12f) b.Encapsulate(x); var gl = po.GetComponentsInChildren<Transform>(true).First(x => x.name == "Glowa"); var cz = Dodatek("Czapka", czapka, "O_Auto", po, Vector3.zero); cz.transform.SetPositionAndRotation(new Vector3(b.center.x, b.max.y - .085f, b.max.z - .105f), Quaternion.Euler(-4, 0, 0)); cz.transform.localScale = new Vector3(b.extents.x / .082f, 1, .92f); cz.transform.SetParent(gl, true);
                // Mundur zamiast zwykłego ubrania, pas z wyposażeniem i radio na ramieniu
                sm.sharedMaterials = sm.sharedMaterials.Select(x => mat.TryGetValue(x.name.Replace("_cialo", "_mundur"), out var q) ? q : x).ToArray(); var ko = po.GetComponentsInChildren<Transform>(true).GroupBy(x => x.name).ToDictionary(x => x.Key, x => x.First());
                var mi = ko["Miednica"]; float wy = mi.position.y + .05f; var bio = wsp.Where(x => Mathf.Abs(x.y - wy) < .03f && Mathf.Abs(x.x - mi.position.x) < .22f).ToArray(); var bb = new Bounds(bio[0], Vector3.zero); foreach (var x in bio) bb.Encapsulate(x);
                var pw = Dodatek("Pas_wyposazenia", Nowa(Siatki.PasWyposazenia(bb.extents.x + .008f, bb.extents.z + .008f)), "O_Auto", po, Vector3.zero); pw.transform.SetPositionAndRotation(new Vector3(bb.center.x, wy, bb.center.z), Quaternion.identity); pw.transform.SetParent(mi, true); Debug.Log($"[BUDOWA] pas policjanta {bb.size:0.000} na {wy:0.00}");
                var ra = ko["Ramie.L"]; var rd = Dodatek("Radio", Nowa(Siatki.Radio()), "O_Auto", po, Vector3.zero); float zn = Mathf.Sign(ra.position.x - mi.position.x); var klatka = wsp.Where(x => Mathf.Abs(x.y - (ra.position.y - .08f)) < .02f && Mathf.Abs(x.x - mi.position.x - zn * .09f) < .03f).Max(x => x.z); rd.transform.SetPositionAndRotation(new Vector3(mi.position.x + zn * .09f, ra.position.y - .08f, klatka + .008f), Quaternion.identity); rd.transform.SetParent(ra.parent, true);
                Debug.Log($"[BUDOWA] czapka: glowa {b.min:0.000} {b.max:0.000} glowa {gl.position:0.000}");
            }
            g.transform.localScale = Vector3.one * 1.22f; g.SetActive(false); return pol;
        }).ToArray();
        policja.rower = rower; policja.jezdziec = jez; policja.pieszy = pieszy; policja.gra = gra; policja.przechodnie = prz; policja.json = zycie; policja.radiowoz = radiowoz; policja.petardy = petardy; pieszy.policja = policja; petardy.policja = policja; prz.policja = policja; gra.policja = policja; gra.przechodnie = prz; var boty = new GameObject("Boty").AddComponent<Boty>(); boty.rower = rower; boty.pieszy = pieszy; boty.siec = siec; boty.boiska = boiska; boty.policja = policja; boty.petardy = petardy; boty.przechodnie = prz; boty.gra = gra; boty.json = zycie; gra.boty = boty; kamienie.policja = policja; kamienie.przechodnie = prz; kamienie.parking = pk; kamienie.pekniecie = Nowa(Siatki.Pekniecie());
        // Tryb policjanta: drugi radiowóz, prowadzony przez gracza, i czapka dla obu postaci
        var sluzba = zg.AddComponent<Sluzba>(); var gw = UnityEngine.Object.Instantiate(rw); gw.name = "Radiowoz_gracza"; var rwg = gw.GetComponent<Radiowoz>(); foreach (var l in rwg.ludzie) UnityEngine.Object.DestroyImmediate(l); rwg.ludzie = new GameObject[0]; rwg.prowadzony = true;
        var sam = gw.AddComponent<Samochod>(); sam.typ = Array.FindIndex(osobowe, o => o.nazwa == "kombi"); sam.promien = opisR.r; sam.dlugosc = opisR.l; sam.szerokosc = opisR.w; sam.nadwozie = rwg.nadwozie; sam.kola = rwg.kola; sam.gra = gra; sam.kamera = k; sam.parking = pk;
        sam.kierowcy = new[] { "Chlopiec", "Dziewczyna" }.Select(n => Posadz(sam.nadwozie, opisR, n, true, 0, -1, true)).ToArray(); foreach (var kr in sam.kierowcy) kr.SetActive(false); gw.SetActive(false);
        sluzba.gra = gra; sluzba.rower = rower; sluzba.pieszy = pieszy; sluzba.jezdziec = jez; sluzba.boty = boty; sluzba.policja = policja; sluzba.przechodnie = prz; sluzba.json = zycie; sluzba.radiowoz = rwg; sluzba.auto = sam; gra.sluzba = sluzba; sluzba.mundury = mat.Where(x => x.Key.EndsWith("_mundur")).Select(x => x.Value).ToArray();
        sluzba.czapki = jez.postacie.Select(po =>
        {
            bool byla = po.gameObject.activeSelf; po.gameObject.SetActive(true); var sm = po.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name != "Kask"); var si = new Mesh(); sm.BakeMesh(si, true); var wsp = si.vertices.Select(x => po.InverseTransformPoint(sm.transform.TransformPoint(x))).ToArray(); float czubek = wsp.Max(x => x.y);
            var b = new Bounds(wsp.First(x => x.y > czubek - .12f), Vector3.zero); foreach (var x in wsp) if (x.y > czubek - .12f) b.Encapsulate(x);
            var cz = Dodatek("Czapka", czapka, "O_Auto", po, new Vector3(b.center.x, b.max.y - .085f, b.max.z - .105f)); cz.transform.localRotation = Quaternion.Euler(-4, 0, 0); cz.transform.localScale = new Vector3(b.extents.x / .082f, 1, .92f); cz.transform.SetParent(po.GetComponentsInChildren<Transform>(true).First(x => x.name == "Glowa"), true); cz.SetActive(false); po.gameObject.SetActive(byla); return cz;
        }).ToArray();
        prz.karetka = ZlozKaretke(os, policja, gra, zycie, klosz, Dodatek);
        // Kanały, krzaki i budowanie baz
        var kanaly = new GameObject("Kanaly").AddComponent<Kanaly>(); kanaly.pieszy = pieszy; kanaly.kamera = k; kanaly.gra = gra; kanaly.json = zycie; kanaly.wlaz = Nowa(Siatki.Wlaz()); kanaly.obrecz = Nowa(Siatki.Obrecz()); kanaly.dziura = Nowa(Siatki.Dziura()); kanaly.szczebel = Nowa(Siatki.Szczebel());
        kanaly.material = mat["O_Auto"]; kanaly.kanal = mat["Kanal"]; kanaly.napisy = Shader.Find("Rower/Napis"); kanaly.slonce = sl; pieszy.kanaly = kanaly; pieszy.las = ot.GetComponent<Las>(); var klatki = new GameObject("Klatki").AddComponent<Klatka>(); klatki.pieszy = pieszy; klatki.kamera = k; klatki.gra = gra; klatki.material = mat["Klatka"]; klatki.napisy = Shader.Find("Rower/Napis"); pieszy.klatka = klatki; gra.kanaly = kanaly; policja.kanaly = kanaly;
        var przepisy = zg.AddComponent<Przepisy>(); przepisy.pieszy = pieszy; przepisy.policja = policja; przepisy.gra = gra; przepisy.json = zycie; gra.przepisy = przepisy; policja.przepisy = przepisy;
        var krzaki = zg.AddComponent<Krzaki>(); krzaki.json = zycie; krzaki.las = las; krzaki.rower = rower; krzaki.pieszy = pieszy; pieszy.krzaki = krzaki; policja.krzaki = krzaki;
        var bazy = new GameObject("Bazy").AddComponent<Bazy>(); bazy.pieszy = pieszy; bazy.gra = gra; bazy.json = zycie; bazy.material = mat["O_Auto"]; bazy.duch = mat["Duch"]; bazy.swiecaca = mat["Swiecaca"]; bazy.kanaly = kanaly; bazy.siatki = Enumerable.Range(0, Bazy.Elementy.Length).Select(i => Nowa(Siatki.ElementBazy(i))).ToArray(); bazy.lezace = Enumerable.Range(0, Bazy.NazwySurowcow.Length).Select(i => Nowa(Siatki.Znalezisko(i))).ToArray(); pieszy.bazy = bazy; gra.bazy = bazy;
        // Plecak na plecach i latarka w dłoni obu postaci gracza; miejsce zmierzone z siatki w pozie wyjściowej
        var plecak = zg.AddComponent<Plecak>(); plecak.pieszy = pieszy; plecak.gra = gra; plecak.kanaly = kanaly; plecak.bazy = bazy; plecak.policja = policja; plecak.json = zycie; plecak.material = mat["O_Auto"]; plecak.modele = Enumerable.Range(0, Plecak.Nazwy.Length).Select(i => Nowa(Siatki.Rzecz(i))).ToArray(); gra.plecak = plecak;
        var mPlecaka = Nowa(Siatki.PlecakNaPlecy()); var mLatarki = Nowa(Siatki.Latarka()); var naPlecach = new List<GameObject>(); var wDloni = new List<GameObject>();
        foreach (var po in jez.postacie)
        {
            bool byla = po.gameObject.activeSelf; po.gameObject.SetActive(true); var ko = po.GetComponentsInChildren<Transform>(true).GroupBy(x => x.name).ToDictionary(x => x.Key, x => x.First()); var wsp = new List<Vector3>();
            foreach (var sm in po.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (sm.name == "Kask") continue; var si = new Mesh(); sm.BakeMesh(si, true); wsp.AddRange(si.vertices.Select(x => po.InverseTransformPoint(sm.transform.TransformPoint(x)))); }
            Vector3 kl = po.InverseTransformPoint(ko["Klatka"].position), ob = po.InverseTransformPoint(ko["Ramie.L"].position); float yp = (kl.y + ob.y) / 2 - .04f, tyl = wsp.Where(x => Mathf.Abs(x.x) < .08f && Mathf.Abs(x.y - yp) < .08f).Min(x => x.z);
            var g = Dodatek("Plecak", mPlecaka, "O_Auto", po, new Vector3(0, yp, tyl)); g.transform.SetParent(ko["Klatka"], true); naPlecach.Add(g);
            var dl = ko["Dlon.R"]; var lt = Dodatek("Latarka", mLatarki, "O_Auto", po, Vector3.zero); lt.transform.SetPositionAndRotation(Vector3.Lerp(dl.position, ko["Wskazujacy.R"].position, .8f), Quaternion.LookRotation(Vector3.Cross(ko["Wskazujacy.R"].position - ko["Maly.R"].position, Vector3.up).sqrMagnitude > 0 ? ko["Wskazujacy.R"].position - ko["Maly.R"].position : po.forward, po.up)); lt.transform.SetParent(dl, true); wDloni.Add(lt);
            po.gameObject.SetActive(byla); Debug.Log($"[BUDOWA] plecak na {yp:0.00}, plecy {tyl:0.000}");
        }
        plecak.naPlecach = naPlecach.ToArray(); plecak.wDloni = wDloni.ToArray();
        ot.AddComponent<Listki>().material = mat["O_Auto"];
        // Plac zabaw i odkrywanie planu osiedla
        var plac = zg.AddComponent<Ogrodek>(); plac.siedzisko = Nowa(Siatki.Siedzisko()); plac.karuzela = Nowa(Siatki.Karuzela()); plac.trampolina = Nowa(Siatki.Trampolina()); plac.material = mat["O_Auto"]; plac.pieszy = pieszy; plac.gra = gra; pieszy.ogrodek = plac;
        var odk = zg.AddComponent<Odkrycia>(); odk.gra = gra; odk.pieszy = pieszy; odk.rower = rower; odk.kanaly = kanaly; odk.bazy = bazy; odk.plecak = plecak; odk.policja = policja; odk.parking = pk; odk.json = zycie; odk.plan = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Tekstury/mapa.png"); odk.skrzynia = Nowa(Siatki.Skrzynia(false)); odk.wieko = Nowa(Siatki.Skrzynia(true)); odk.material = mat["O_Auto"]; gra.odkrycia = odk; pieszy.odkrycia = odk;
        // Najpierw miejsca na osiedlu, potem skatepark, wieża i góra
        var park = mapa.starty.Skip(1).ToArray();
        gra.nazwyStartow = os.starty.Concat(park).Select(x => x.nazwa).ToArray(); gra.katy = os.starty.Concat(park).Select(x => x.kat).ToArray();
        gra.starty = os.starty.Select(x => W(x.p)).Concat(park.Select(x => W(x.p) + przes)).ToArray();
        gra.zjazd = Enumerable.Range(0, mapa.zjazd.Length / 3).Select(i => W(mapa.zjazd, 3 * i) + przes).ToArray();
        // Na końcu boiska przy szkole: między koszami a boiskiem piłkarskim, przodem do bramki
        var noga = os.boiska.First(x => x.noga); Vector3 sr = W(noga.p), osN = new Vector3(noga.os[0], 0, noga.os[1]), doKoszy = os.boiska.Where(x => !x.noga).Select(x => W(x.p) - sr).OrderBy(x => x.magnitude).First(); if (Vector3.Dot(osN, doKoszy) < 0) osN = -osN;
        gra.nazwyStartow = gra.nazwyStartow.Append("Boiska przy szkole").ToArray(); gra.starty = gra.starty.Append(sr + osN * (noga.a - 3) + Vector3.up * .3f).ToArray(); gra.katy = gra.katy.Append(Mathf.Atan2(-osN.x, -osN.z) * Mathf.Rad2Deg).ToArray();
        gra.nazwyStartow = gra.nazwyStartow.Concat(os.startyMiasta.Select(x => x.nazwa)).ToArray(); gra.starty = gra.starty.Concat(os.startyMiasta.Select(x => W(x.p))).ToArray(); gra.katy = gra.katy.Concat(os.startyMiasta.Select(x => x.kat)).ToArray();
        var woda = zg.AddComponent<Woda>(); woda.gra = gra; woda.rower = rower; woda.pieszy = pieszy;
        rg.transform.position = gra.starty[1];

        // Ruch uliczny: dwie pętle wokół osiedla i jedna przez śródmieście
        var los = new System.Random(5); int lak = 0; var bus1 = os.auta.First(a => a.nazwa == "autobus");
        Color[] lakiery = { new Color(.72f, .73f, .75f), new Color(.10f, .10f, .11f), new Color(.55f, .06f, .05f), new Color(.88f, .88f, .86f), new Color(.07f, .16f, .38f), new Color(.30f, .32f, .34f), new Color(.12f, .28f, .20f) };
        foreach (var petla in os.trasy)
        {
            var tr = Enumerable.Range(0, petla.p.Length / 3).Select(i => W(petla.p, 3 * i)).ToArray(); float dl = 0; for (int i = 1; i < tr.Length; i++) dl += Vector3.Distance(tr[i - 1], tr[i]);
            int ile = Mathf.RoundToInt(dl / 270);
            for (int i = 0; i < ile; i++)
            {
                bool bus = i % 5 == 1; var o = bus ? bus1 : osobowe[los.Next(osobowe.Length)]; var a = Auto(o, bus ? 6 : 1 + los.Next(3)); var ruch = a.AddComponent<Ruch>();
                ruch.trasa = tr; ruch.start = dl * i / ile + (float)los.NextDouble() * 40; ruch.predkosc = bus ? 10 : 11.5f; ruch.promien = o.r; ruch.dlugosc = o.l;
                ruch.lakier = bus ? new Color(.68f, .07f, .06f) : lakiery[lak++ % lakiery.Length]; ruch.kola = a.GetComponentsInChildren<Transform>().Where(x => x.name == "Kolo").ToArray();
            }
        }
        Odbicia(W(os.starty[1].p) + Vector3.up * 9);
        EditorSceneManager.SaveScene(sc, Scena);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scena, true) };
    }

    /// <summary>Zdjęcie otoczenia we wszystkie strony: odbija się w szybach, lakierze i metalu.</summary>
    static void Odbicia(Vector3 skad)
    {
        const string plik = "Assets/Materialy/Odbicia.cubemap"; var k = new Cubemap(256, TextureFormat.RGB24, true) { name = "Odbicia" };
        var kam = new GameObject("Aparat").AddComponent<Camera>(); kam.transform.position = skad; kam.nearClipPlane = 1; kam.farClipPlane = 700; kam.clearFlags = CameraClearFlags.Skybox;
        if (!kam.RenderToCubemap(k)) Debug.LogError("[BUDOWA] brak zdjęcia odbić"); UnityEngine.Object.DestroyImmediate(kam.gameObject);
        k.SmoothEdges(2); k.Apply(true); AssetDatabase.DeleteAsset(plik); AssetDatabase.CreateAsset(k, plik);
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = k; RenderSettings.reflectionIntensity = 1;
    }

    /// <summary>Jadące auto: nadwozie i cztery osobne koła, żeby mogły się kręcić.</summary>
    static GameObject Auto(OpisAuta o, int ludzi)
    {
        GameObject Czesc(string n, string siatka, Transform rodzic) { var g = new GameObject(n); g.transform.SetParent(rodzic, false); g.AddComponent<MeshFilter>().sharedMesh = siatki[siatka]; g.AddComponent<MeshRenderer>().sharedMaterial = mat["O_Auto"]; return g; }
        var a = new GameObject("Auto_" + o.nazwa); Wnetrze(Czesc("Nadwozie", $"Auto_{o.nazwa}_jazda", a.transform), o, ludzi); a.AddComponent<Rigidbody>().isKinematic = true;
        // Siatka koła patrzy na zewnątrz w stronę -X
        foreach (float z in o.osie) foreach (int zn in new[] { -1, 1 }) { var k = Czesc("Kolo", $"Auto_{o.nazwa}_kolo", a.transform); k.transform.localPosition = new Vector3(zn * o.kx, o.r, z); k.transform.localRotation = Quaternion.Euler(0, zn < 0 ? 0 : 180, 0); }
        bool bus = o.nazwa == "autobus"; var b = a.AddComponent<BoxCollider>(); float dol = .25f, gora = bus ? o.h : .92f; b.center = new Vector3(0, (dol + gora) / 2, 0); b.size = new Vector3(o.w - .03f, gora - dol, o.l);
        if (!bus) { var g = a.AddComponent<BoxCollider>(); g.center = new Vector3(0, (.9f + o.h) / 2, -.35f); g.size = new Vector3(1.4f, o.h - .9f, o.l * .5f); }
        foreach (var t in a.GetComponentsInChildren<Transform>()) t.gameObject.layer = 10;
        return a;
    }

    static readonly Dictionary<(string, bool), (Mesh[] m, Material[][] mt)> siedzacy = new Dictionary<(string, bool), (Mesh[], Material[][])>(); static readonly Dictionary<string, Mesh[]> wnetrza = new Dictionary<string, Mesh[]>();
    static float Siedzenie(OpisAuta o) => o.nazwa == "autobus" ? 1.35f : o.h - .98f;
    static float Rzad(OpisAuta o) => o.nazwa == "autobus" ? 4.7f : o.nazwa == "dostawczy" ? .62f : .18f;

    /// <summary>Z bliska nadwozie ma przezroczyste szyby, fotele i ludzi, z daleka wystarczy pełny model z ciemnymi szybami.</summary>
    static void Wnetrze(GameObject nadwozie, OpisAuta o, int ludzi)
    {
        bool bus = o.nazwa == "autobus"; float y = Siedzenie(o), z = Rzad(o);
        if (!wnetrza.TryGetValue(o.nazwa, out var s) || !s[0])
        {
            var (bl, sz, wn) = Siatki.Rozdziel(siatki[$"Auto_{o.nazwa}_jazda"]); s = new[] { bl, sz, wn, Siatki.Fotele("Fotele_" + o.nazwa, y, z, bus ? .78f : .37f, bus ? 1.15f : .92f, bus ? 7 : 2) }; foreach (var m in s) Siatki.Dodaj(m); wnetrza[o.nazwa] = s; Debug.Log($"[BUDOWA] wnętrze {o.nazwa}: szyb {sz.triangles.Length / 3} trójkątów");
        }
        var blisko = new List<Renderer>(); void Czesc(string n, Mesh m, string mt, bool cien) { var g = new GameObject(n); g.transform.SetParent(nadwozie.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat[mt]; r.shadowCastingMode = cien ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; blisko.Add(r); }
        Czesc("Nadwozie", s[0], "O_Auto", true); Czesc("Szyby", s[1], "SzybaAuta", false); Czesc("Wnetrze", s[2], "O_Auto", false); Czesc("Fotele", s[3], "O_Auto", false);
        var los = new System.Random(licznikAut++ * 7 + 3); for (int i = 0; i < ludzi; i++) blisko.AddRange(Posadz(nadwozie.transform, o, los.Next(2) == 0 ? "Chlopiec" : "Dziewczyna", i == 0, bus ? (i + 1) / 2 + (i > 2 ? 1 : 0) : i / 2, i % 2 == 0 ? -1 : 1).GetComponentsInChildren<Renderer>());
        var lod = nadwozie.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.055f, blisko.ToArray()), new LOD(0, new Renderer[] { nadwozie.GetComponent<MeshRenderer>() }) }); lod.RecalculateBounds();
    }
    static int licznikAut;

    /// <summary>Karetka na podwoziu furgonu, dwoje ratowników i nosze z pacjentem.</summary>
    static Karetka ZlozKaretke(Osiedle os, Policja policja, Gra gra, TextAsset zycie, Mesh klosz, Func<string, Mesh, string, Transform, Vector3, GameObject> dodatek)
    {
        Mesh Nowa(Mesh m) { Siatki.Dodaj(m); return m; }
        var o = os.auta.First(a => a.nazwa == "kurier"); var g = Auto(o, 0); g.name = "Karetka_auto"; var a = g.AddComponent<Radiowoz>(); a.napisy = Shader.Find("Rower/Napis"); a.promien = o.r; a.dlugosc = o.l; a.rozstaw = o.osie[0] - o.osie[1];
        a.karetka = true; a.napis = "AMBULANS"; a.dzwiek = "syrena_karetki"; a.lakier = new Color(.93f, .93f, .91f); a.nadwozie = g.transform.Find("Nadwozie"); a.kola = g.GetComponentsInChildren<Transform>().Where(x => x.name == "Kolo").ToArray();
        dodatek("Pas", Nowa(Siatki.Pas(siatki["Auto_kurier_jazda"], .62f, .86f, -2.55f, 2.1f, new Color32(206, 24, 26, 150))), "O_Auto", a.nadwozie, Vector3.zero);
        foreach (float z in new[] { 1.05f, -2.2f }) dodatek("Belka", Nowa(Siatki.Belka()), "O_Auto", a.nadwozie, new Vector3(0, o.h - .03f, z));
        a.lampy = new[] { (-.34f, 1.05f), (.34f, 1.05f), (-.34f, -2.2f), (.34f, -2.2f) }.Select(p => dodatek("Kogut", klosz, "Kogut", a.nadwozie, new Vector3(p.Item1, o.h + .02f, p.Item2)).GetComponent<Renderer>()).ToArray();
        a.swiatla = new[] { -1, 1 }.Select(z => { var l = new GameObject("Blysk").AddComponent<Light>(); l.transform.SetParent(a.nadwozie, false); l.transform.localPosition = new Vector3(z * 1.1f, o.h + .4f, .4f); l.type = LightType.Point; l.color = new Color(.15f, .35f, 1); l.range = 16; l.intensity = .8f; l.shadows = LightShadows.None; l.enabled = false; return l; }).ToArray();
        GameObject Ratownik(GameObject x) { foreach (var r in x.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m => m && mat.TryGetValue(m.name.Replace("_cialo", "_ratownik").Replace("_mundur", "_ratownik"), out var q) ? q : m).ToArray(); return x; }
        a.ludzie = new[] { Ratownik(Posadz(a.nadwozie, o, "Chlopiec", true, 0, -1)), Ratownik(Posadz(a.nadwozie, o, "Dziewczyna", false, 0, 1)) };
        var k = new GameObject("Karetka").AddComponent<Karetka>(); k.auto = a; k.policja = policja; k.gra = gra; k.json = zycie;
        k.ludzie = new[] { 0, 1 }.Select(i =>
        {
            var c = new GameObject("Ratownik" + i) { layer = 8 }; c.transform.SetParent(k.transform); c.AddComponent<CharacterController>(); var p = c.AddComponent<Policjant>(); var jz = c.AddComponent<Jezdziec>(); jz.rower = p; jz.postacie = new[] { "Chlopiec", "Dziewczyna" }.Select(n => Ratownik(Wstaw(n + "_przechodzien", c.transform)).transform).ToArray();
            foreach (var x in c.GetComponentsInChildren<Animator>()) UnityEngine.Object.DestroyImmediate(x); foreach (var r in c.GetComponentsInChildren<Renderer>(true)) if (r.name == "Kask") r.gameObject.SetActive(false);
            c.transform.localScale = Vector3.one * 1.22f; c.SetActive(false); return p;
        }).ToArray();
        k.nosze = new GameObject("Nosze").transform; k.nosze.SetParent(k.transform); dodatek("Nosze", Nowa(Siatki.Nosze()), "O_Auto", k.nosze, Vector3.zero); var koc = Nowa(Siatki.Koc());
        k.pacjenci = new[] { "Chlopiec", "Dziewczyna" }.Select(n =>
        {
            var c = new GameObject("Pacjent_" + n); c.transform.SetParent(k.nosze, false); c.transform.localPosition = new Vector3(0, .80f, -.30f); var (m, mt) = Siedzacy(n, false, true); for (int i = 0; i < m.Length; i++) { var x = new GameObject("Osoba"); x.transform.SetParent(c.transform, false); x.transform.localRotation = Quaternion.Euler(-14, 0, 0); x.transform.localScale = Vector3.one * 1.1f; x.AddComponent<MeshFilter>().sharedMesh = m[i]; x.AddComponent<MeshRenderer>().sharedMaterials = mt[i]; }
            dodatek("Koc", koc, "O_Auto", c.transform, Vector3.zero); c.SetActive(false); return c;
        }).ToArray();
        return k;
    }

    /// <summary>Sadza człowieka w aucie: rząd od przodu i strona (-1 lewa). Policjant dostaje granatowe ubranie.</summary>
    static GameObject Posadz(Transform nadwozie, OpisAuta o, string kto, bool ster, int rzad, int strona, bool policjant = false)
    {
        bool bus = o.nazwa == "autobus"; var g = new GameObject("Czlowiek"); g.transform.SetParent(nadwozie, false); g.transform.localPosition = new Vector3(strona * (bus ? .78f : .37f), Siedzenie(o), Rzad(o) - rzad * (bus ? 1.15f : .92f) - .06f);
        var (m, mt) = siedzacy[(kto, ster)]; for (int i = 0; i < m.Length; i++) { var c = new GameObject(policjant ? "Policjant" : "Osoba"); c.transform.SetParent(g.transform, false); c.AddComponent<MeshFilter>().sharedMesh = m[i]; var r = c.AddComponent<MeshRenderer>(); r.sharedMaterials = policjant ? mt[i].Select(x => mat.TryGetValue(x.name.Replace("_cialo", "_mundur"), out var q) ? q : x).ToArray() : mt[i]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        return g;
    }

    /// <summary>Zamienia model postaci w nieruchomą siatkę w pozie siedzącej albo półleżącej na noszach, z miednicą w zerze.</summary>
    static (Mesh[], Material[][]) Siedzacy(string kto, bool ster, bool nosze = false)
    {
        var g = Wstaw(kto); var kosci = g.GetComponentsInChildren<Transform>().GroupBy(x => x.name).ToDictionary(x => x.Key, x => x.First()); void Kieruj(string a, string b, Vector3 d) { Transform x = kosci[a], y = kosci[b]; x.rotation = Quaternion.FromToRotation(y.position - x.position, d) * x.rotation; }
        foreach (string s in new[] { "L", "R" })
        {
            float zn = Mathf.Sign(kosci["Udo." + s].position.x - kosci["Miednica"].position.x); Kieruj("Udo." + s, "Podudzie." + s, new Vector3(zn * (nosze ? .05f : .16f), nosze ? -.20f : .05f, 1)); Kieruj("Podudzie." + s, "Stopa." + s, nosze ? new Vector3(0, -.28f, 1) : new Vector3(0, -1, .32f));
            Kieruj("Ramie." + s, "Przedramie." + s, ster ? new Vector3(zn * .10f, -.62f, .62f) : new Vector3(zn * .10f, -1, .12f)); Kieruj("Przedramie." + s, "Dlon." + s, ster ? new Vector3(-zn * .20f, .22f, .9f) : new Vector3(-zn * .30f, -.25f, .9f));
        }
        Vector3 zero = kosci["Miednica"].position + Vector3.down * .10f; var w = new List<Mesh>(); var mt = new List<Material[]>();
        foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (r.name == "Kask") continue; var m = new Mesh { name = $"Siedzacy_{kto}_{r.name}_{(nosze ? "nosze" : ster ? "ster" : "obok")}" }; r.BakeMesh(m, true); var v = m.vertices; var n = m.normals; for (int i = 0; i < v.Length; i++) { v[i] = r.transform.TransformPoint(v[i]) - zero; n[i] = r.transform.TransformDirection(n[i]); } m.vertices = v; m.normals = n; m.RecalculateTangents(); m.RecalculateBounds(); Siatki.Dodaj(m); w.Add(m); mt.Add(r.sharedMaterials); Debug.Log($"[BUDOWA] {m.name} {m.vertexCount} wierzchołków, {m.bounds.min:0.00} {m.bounds.max:0.00}");
        }
        UnityEngine.Object.DestroyImmediate(g); return (w.ToArray(), mt.ToArray());
    }

    /// <summary>Sześcian z białymi wierzchołkami, bo shader mnoży przez ich kolor.</summary>
    static Mesh BialySzescian()
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); var m = UnityEngine.Object.Instantiate(g.GetComponent<MeshFilter>().sharedMesh); UnityEngine.Object.DestroyImmediate(g);
        m.name = "Szescian"; m.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), m.vertexCount).ToArray(); Siatki.Dodaj(m); return m;
    }

    static void Zbuduj(string gdzie = "Gra/RowerPlock.exe", BuildTarget cel = BuildTarget.StandaloneWindows64)
    {
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scena }, locationPathName = gdzie, target = cel, options = BuildOptions.None });
        Debug.Log($"[BUDOWA] wynik={r.summary.result} bledy={r.summary.totalErrors} czas={r.summary.totalTime.TotalSeconds:0}s");
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }
}
