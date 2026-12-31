# Postacie do gry z modeli Microsoft Rocketbox (licencja MIT): szkielet gry, palce zgięte do chwytu, kask, maska koszulki.
# blender -b --factory-startup -P Narzedzia/postac.py   (potem: python Narzedzia/postac_tekstury.py)
import math
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

TU = Path(__file__).parent
ZRODLA, CEL = TU / "dane" / "postacie", TU.parent / "Assets" / "Modele"
POSTACIE = (("Male_Child_01", "Chlopiec"), ("Female_Child_01", "Dziewczyna"))
# Kość gry: (rodzic, kość modelu, z której bierze początek)
SZKIELET = {
    "Miednica": (None, "Pelvis"), "Kregoslup": ("Miednica", "Spine"), "Klatka": ("Kregoslup", "Spine1"), "Szyja": ("Klatka", "Neck"), "Glowa": ("Szyja", "Head"),
    **{f"{n}.{s}": (r if r in ("Klatka", "Miednica") else f"{r}.{s}", f"{s} {z}") for s in "LR" for n, r, z in (
        ("Obojczyk", "Klatka", "Clavicle"), ("Ramie", "Obojczyk", "UpperArm"), ("Przedramie", "Ramie", "Forearm"), ("Dlon", "Przedramie", "Hand"), ("Palce", "Dlon", "Finger2"),
        ("Wskazujacy", "Dlon", "Finger1"), ("Maly", "Dlon", "Finger4"), ("Udo", "Miednica", "Thigh"), ("Podudzie", "Udo", "Calf"), ("Stopa", "Podudzie", "Foot"))},
}
PROSTE = {"Pelvis": "Miednica", "Spine": "Kregoslup", "Spine1": "Klatka", "Spine2": "Klatka", "Neck": "Szyja"}
STRONNE = {"Clavicle": "Obojczyk", "UpperArm": "Ramie", "Forearm": "Przedramie", "Hand": "Dlon", "Thigh": "Udo", "Calf": "Podudzie", "Foot": "Stopa", "Toe": "Stopa"}


def kosc_gry(n):
    """Do której kości gry należą wierzchołki kości modelu; twarz w całości do głowy."""
    c = n.split(" ", 1)[1]
    if c in PROSTE:
        return PROSTE[c]
    if c[:2] in ("L ", "R "):
        r = c[2:]
        if r.startswith("Finger"):
            return ("Dlon." if r.startswith("Finger0") else "Palce.") + c[0]
        for k, v in STRONNE.items():
            if r.startswith(k):
                return f"{v}.{c[0]}"
    return "Glowa"


def obrot(punkt, os, stopnie):
    return Matrix.Translation(punkt) @ Matrix.Rotation(math.radians(stopnie), 4, os) @ Matrix.Translation(-punkt)


def poza(arm):
    """Macierze kości modelu: palce lekko zgięte w dwóch dalszych stawach, stopy prosto do przodu."""
    P = {b.name: arm.matrix_world @ b.head_local for b in arm.data.bones}
    pre = next(iter(P)).split(" ")[0] + " "
    M = {n: Matrix.Identity(4) for n in P}
    for s in "LR":
        reka, k = P[f"{pre}{s} Hand"], lambda i: P[f"{pre}{s} Finger{i}"]
        os = (k("1") - k("4")).normalized()
        srodek = (k("1") + k("2") + k("3") + k("4")) / 4
        # Dodatni kąt ma zginać w stronę wnętrza dłoni, czyli tam, gdzie palce są już trochę zgięte
        if (os.cross(srodek - reka)).dot(k("22") - (srodek + (srodek - reka))) < 0:
            os = -os
        for f in "1234":
            a = obrot(k(f), os, 6)
            b = a @ obrot(k(f + "1"), os, 38)
            c = b @ obrot(k(f + "2"), os, 26)
            for n, m in ((f, a), (f + "1", b), (f + "2", c), (f + "Nub", c)):
                if f"{pre}{s} Finger{n}" in M:
                    M[f"{pre}{s} Finger{n}"] = m
        st, pal = P[f"{pre}{s} Foot"], P[f"{pre}{s} Toe0"]
        kat = math.degrees(math.atan2(pal.x - st.x, -(pal.y - st.y)))
        for n in M:
            if n.startswith((f"{pre}{s} Foot", f"{pre}{s} Toe")):
                M[n] = obrot(st, Vector((0, 0, 1)), -kat * .8)
    return pre, P, M


def zegnij(o, M):
    """Nakłada pozę na siatkę i zwraca wagi kości gry dla każdego wierzchołka."""
    grupy = {g.index: g.name for g in o.vertex_groups}
    wagi = []
    for v in o.data.vertices:
        p, suma, w, razem = o.matrix_world @ v.co, Vector(), {}, 0
        for g in v.groups:
            n = grupy[g.group]
            if g.weight <= 0 or n not in M:
                continue
            suma += (M[n] @ p) * g.weight
            razem += g.weight
            w[kosc_gry(n)] = w.get(kosc_gry(n), 0) + g.weight
        v.co = suma / razem
        wagi.append({k: x / razem for k, x in w.items()})
    o.parent = None
    o.matrix_world = Matrix.Identity(4)
    return wagi


def nowy_szkielet(pre, P, M):
    d = bpy.data.armatures.new("Szkielet")
    a = bpy.data.objects.new("Szkielet", d)
    bpy.context.scene.collection.objects.link(a)
    bpy.context.view_layer.objects.active = a
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (rodzic, zr) in SZKIELET.items():
        b = d.edit_bones.new(n)
        b.head = M[pre + zr] @ P[pre + zr]
        b.tail = b.head + Vector((0, 0, .05))
        if rodzic:
            b.parent = d.edit_bones[rodzic]
    bpy.ops.object.mode_set(mode="OBJECT")
    return a


def przypnij(o, arm, wagi):
    o.vertex_groups.clear()
    o.modifiers.clear()
    g = {n: o.vertex_groups.new(name=n) for n in SZKIELET}
    for i, w in enumerate(wagi):
        for n, x in w.items():
            g[n].add([i], x, "REPLACE")
    o.modifiers.new("Szkielet", "ARMATURE").object = arm
    o.parent = arm


def wczytaj_kask():
    """Kask zdjęty ze starej postaci: tamta głowa była obrócona o 42 stopnie. Zwraca siatkę i obrys starej czaszki."""
    przed = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(TU / "zrodla" / "kask.fbx"))
    nowe = [x for x in bpy.data.objects if x not in przed]
    o = next(x for x in nowe if x.type == "MESH")
    R = Matrix.Rotation(math.radians(42), 4, "Z")
    nazwy = [m.name.split(".")[0] for m in o.data.materials]
    wsp = [R @ o.matrix_world @ v.co for v in o.data.vertices]
    sciany = [list(p.vertices) for p in o.data.polygons if nazwy[p.material_index] in ("Kask", "Guma") and min(wsp[i].z for i in p.vertices) > 1.333]
    glowa = np.array([wsp[i] for p in o.data.polygons if nazwy[p.material_index] in ("Skora", "Wlosy") for i in p.vertices if wsp[i].z > 1.35])
    ile = sorted({i for s in sciany for i in s})
    nr = {i: k for k, i in enumerate(ile)}
    v, s = np.array([wsp[i] for i in ile]), [[nr[i] for i in q] for q in sciany]
    for x in nowe:
        bpy.data.objects.remove(x, do_unlink=True)
    for m in list(bpy.data.materials):                  # nazwa Kask ma być wolna dla nowego materiału
        bpy.data.materials.remove(m)
    return v, s, glowa


def obrys(q):
    return q.min(0), q.max(0)


def pasek(punkty, bvh, szer=.0045):
    """Pasek kasku ułożony na skórze."""
    v, s = [], []
    pp = []
    for a, b in zip(punkty, punkty[1:]):
        pp += [a.lerp(b, i / 5) for i in range(5)]
    pp.append(punkty[-1])
    na = []
    for p in pp:
        t, n, _, _ = bvh.find_nearest(p)
        na.append((t + n * .0035, n))
    for i, (p, n) in enumerate(na):
        k = (na[min(i + 1, len(na) - 1)][0] - na[max(i - 1, 0)][0]).normalized()
        b = n.cross(k).normalized() * szer
        v += [p - b, p + b]
        if i:
            j = 2 * i
            s += [[j - 2, j - 1, j + 1, j]]
    return v, s


def zaloz_kask(o, wzor):
    """Dopasowuje kask do czaszki i chowa pod nim włosy."""
    v, s, stara = wzor
    me = o.data
    gl = np.array([x.co for x in me.vertices])
    gora = gl[:, 2].max()
    # Czaszka bez kitki: tylko punkty w pasie nad uszami, blisko środka
    cz = gl[(gl[:, 2] > gora - .075) & (np.abs(gl[:, 0]) < .1)]
    a0, a1 = obrys(stara)
    b0, b1 = obrys(cz)
    sk = np.array([(b1[0] - b0[0]) / (a1[0] - a0[0]), (b1[1] - b0[1]) / (a1[1] - a0[1]), 1])
    sk = np.clip(sk * 1.05, .84, 1.12)
    sk[2] = (sk[0] + sk[1]) / 2
    sr_a, sr_b = (a0 + a1) / 2, (b0 + b1) / 2
    n = (v - sr_a) * sk + sr_b
    n[:, 2] = (v[:, 2] - a1[2]) * sk[2] + gora - .006
    # Kask lekko opuszczony na czoło
    bvh = BVHTree.FromPolygons([Vector(p) for p in n], s)
    c = Vector((sr_b[0], sr_b[1], gora - .075))
    dol = n[:, 2].min()
    for x in me.vertices:
        d = x.co - c
        if x.co.z < dol - .005 or d.length < .02:
            continue
        # Kilka promieni wokół, żeby przez otwory w kasku nie wystawały kępki
        r = 9
        for q in (Vector(), Vector((.18, 0, 0)), Vector((-.18, 0, 0)), Vector((0, .18, 0)), Vector((0, -.18, 0)), Vector((0, 0, .18))):
            t = bvh.ray_cast(c, (d.normalized() + q).normalized(), .3)
            if t[0]:
                r = min(r, t[3])
        if d.length > r - .005 and r < 9:
            x.co = c + d.normalized() * (r - .005)
    skora = BVHTree.FromPolygons([x.co for x in me.vertices], [list(p.vertices) for p in me.polygons])
    n, s = [Vector(p) for p in n], [list(q) for q in s]
    przod = sr_b[1]
    # Podbródek: idąc w dół twarzy, pierwsze miejsce, w którym profil cofa się w stronę szyi
    profil = [(z, min((x.co.y for x in me.vertices if abs(x.co.x) < .02 and abs(x.co.z - z) < .008), default=9)) for z in np.arange(gora - .15, gora - .28, -.004)]
    twarz = min(y for _, y in profil[:8])
    dol_b = next(z for z, y in profil if y > twarz + .034)
    for zn in (-1, 1):
        for od in (-.030, .038):
            pp, ss = pasek([Vector((zn * .085, przod + od, dol + .012)), Vector((zn * .085, przod + od * .35 - .004, gora - .155)), Vector((zn * .05, twarz + .06, dol_b + .012)), Vector((0, twarz + .045, dol_b - .004))], skora)
            k = len(n)
            n += pp
            s += [[k + i for i in q] for q in ss] + [[k + i for i in reversed(q)] for q in ss]
    m = bpy.data.meshes.new("Kask")
    m.from_pydata(n, [], s)
    m.materials.append(bpy.data.materials.new("Kask"))
    k = bpy.data.objects.new("Kask", m)
    bpy.context.scene.collection.objects.link(k)
    return k


def gladko(o, polacz):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    if polacz:
        # Szew na szyi: te same punkty w dwóch materiałach dałyby widoczną krawędź
        if o.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.remove_doubles(threshold=.00002)
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.shade_smooth()


for plik, nazwa in POSTACIE:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    wzor = wczytaj_kask()
    bpy.ops.import_scene.fbx(filepath=str(ZRODLA / f"{plik}.fbx"))
    stary = next(x for x in bpy.data.objects if x.type == "ARMATURE")
    cialo = next(x for x in bpy.data.objects if x.type == "MESH")
    gladko(cialo, True)
    pre, P, M = poza(stary)
    wagi = zegnij(cialo, M)
    arm = nowy_szkielet(pre, P, M)
    bpy.data.objects.remove(stary, do_unlink=True)
    cialo.name = cialo.data.name = "Cialo"
    for m in cialo.data.materials:
        m.name = f"{nazwa}_{'glowa' if 'head' in m.name else 'cialo'}"
    kask = zaloz_kask(cialo, wzor)
    przypnij(cialo, arm, wagi)
    przypnij(kask, arm, [{"Glowa": 1}] * len(kask.data.vertices))
    gladko(kask, False)
    print("POSTAC", nazwa, "trojkaty", sum(len(p.vertices) - 2 for o in (cialo, kask) for p in o.data.polygons), "wzrost", round(max(v.co.z for v in cialo.data.vertices), 3))
    bpy.ops.export_scene.fbx(filepath=str(CEL / f"{nazwa}.fbx"), object_types={"MESH", "ARMATURE"}, add_leaf_bones=False, bake_anim=False, mesh_smooth_type="OFF")
    bpy.ops.wm.save_as_mainfile(filepath=str(ZRODLA / f"{nazwa}.blend"))

    # Lżejsza wersja bez kasku dla przechodniów: przeglądarka wysyła siatkę każdej postaci do karty w każdej klatce
    bpy.data.objects.remove(kask, do_unlink=True)
    m = cialo.modifiers.new("Mniej", "DECIMATE")
    m.ratio = 4200 / sum(len(p.vertices) - 2 for p in cialo.data.polygons)
    m.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = cialo
    while cialo.modifiers.find("Mniej") > 0:             # przed szkieletem, żeby wagi kości zostały
        bpy.ops.object.modifier_move_up(modifier="Mniej")
    bpy.ops.object.modifier_apply(modifier="Mniej")
    print("POSTAC", nazwa, "przechodzien", len(cialo.data.polygons))
    bpy.ops.export_scene.fbx(filepath=str(CEL / f"{nazwa}_przechodzien.fbx"), object_types={"MESH", "ARMATURE"}, add_leaf_bones=False, bake_anim=False, mesh_smooth_type="OFF")
