using UnityEngine;

/// <summary>Piłka do nogi albo do kosza. W grze wspólnej jej ruch nadaje gracz, który dotknął jej ostatni.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Pilka : MonoBehaviour
{
    public bool doKosza; public int nr;
    public Rigidbody Cialo { get; private set; }
    public bool Moja { get; private set; }
    public bool Trzymana { get => trzymana; private set { trzymana = value; Cialo.detectCollisions = !value; } }          // przeze mnie albo przez innego gracza
    public Vector3 SkadRzut { get; private set; }
    public float Promien => doKosza ? .12f : .11f;
    Vector3 start; float dotyk = -9, bezruch, dzwiek; bool dotyka, trzymana; Vector3 celSieci; bool zSieci;

    void Awake()
    {
        Cialo = GetComponent<Rigidbody>(); start = transform.position; gameObject.layer = 11;
        Cialo.mass = doKosza ? .6f : .43f; Cialo.angularDamping = .9f; Cialo.maxAngularVelocity = 60;
        Cialo.interpolation = RigidbodyInterpolation.Interpolate; Cialo.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var k = gameObject.AddComponent<SphereCollider>(); k.radius = Promien;
        k.material = new PhysicsMaterial("pilka") { bounciness = doKosza ? .78f : .62f, dynamicFriction = .5f, staticFriction = .5f, bounceCombine = PhysicsMaterialCombine.Maximum };
    }

    public void Dotknij() { Moja = true; dotyk = Time.time; zSieci = false; bezruch = 0; SkadRzut = transform.position; }

    public void Chwyc() { Dotknij(); Trzymana = true; if (!Cialo.isKinematic) { Cialo.linearVelocity = Cialo.angularVelocity = Vector3.zero; } Cialo.isKinematic = true; }

    public void Pusc(Vector3 v)
    {
        Dotknij(); Trzymana = false; Cialo.isKinematic = false; SkadRzut = transform.position;
        Cialo.linearVelocity = v; Cialo.angularVelocity = Vector3.Cross(v, Vector3.up).normalized * (doKosza ? 6 : -v.magnitude / Promien * .3f);
    }

    public void Kopnij(Vector3 v) { Pusc(v); Dzwiek.Graj("odbicie", transform.position, .9f, 1.15f); }

    /// <summary>Kopnięcie przez bota: gol nie daje graczowi punktów.</summary>
    public void KopnijObcy(Vector3 v) { if (Trzymana) return; Pusc(v); Moja = false; Dzwiek.Graj("odbicie", transform.position, .8f, 1.15f); }

    /// <summary>Wraca na środek boiska, np. po golu.</summary>
    public void NaSrodek() { Trzymana = false; Cialo.isKinematic = false; Cialo.linearVelocity = Cialo.angularVelocity = Vector3.zero; Cialo.position = start; transform.position = start; bezruch = 0; }

    /// <summary>Stan od innego gracza. Zwraca się do niego tylko, gdy sam przed chwilą nie dotknąłem piłki.</summary>
    public void ZSieci(Vector3 p, Vector3 v, bool trzymana)
    {
        if (Moja && (Time.time - dotyk < .4f || Trzymana)) return;
        Moja = false; Trzymana = trzymana; bezruch = 0; zSieci = true; celSieci = p;
        if (Cialo.isKinematic != trzymana) Cialo.isKinematic = trzymana;
        if (trzymana) return;
        Vector3 d = p - Cialo.position; if (d.magnitude > 1.2f) { Cialo.position = p; d = Vector3.zero; }
        Cialo.linearVelocity = v + d * 3;
    }

    /// <summary>Gracz, który trzymał piłkę, wyszedł z gry.</summary>
    public void Zwolnij() { if (Trzymana && !Moja) { Trzymana = false; Cialo.isKinematic = false; } }

    void FixedUpdate()
    {
        if (Trzymana)
        {
            if (!Moja && zSieci) Cialo.MovePosition(Vector3.Lerp(Cialo.position, celSieci, .15f));
            return;
        }
        // W powietrzu leci swobodnie, po ziemi toczy się coraz wolniej
        Cialo.linearDamping = dotyka ? .35f : 0; dotyka = false;
        // Zgubiona piłka po chwili wraca na boisko
        Vector3 p = Cialo.position; bool spadla = p.y < Otoczenie.Dane.Teren(p.x, p.z) - 6; bezruch += Time.fixedDeltaTime;
        if (spadla || bezruch > 25 && (p - start).sqrMagnitude > 45 * 45) NaSrodek();
    }

    void OnCollisionStay() => dotyka = true;

    void OnCollisionEnter(Collision c)
    {
        float v = c.relativeVelocity.magnitude; if (v < .8f || Time.time - dzwiek < .06f) return;
        dzwiek = Time.time; Dzwiek.Graj("odbicie", transform.position, Mathf.Clamp01(v / 11) * .8f, doKosza ? .85f : 1);
    }
}
