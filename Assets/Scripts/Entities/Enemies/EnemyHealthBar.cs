using UnityEngine;
using UnityEngine.UI;

/// Health bar above an enemy's head.
/// Put this on the Enemy root (the object with the Enemy script). It reads Entity.Attributes
/// (health / maxHealth), so it works with the team's TakeDamage / Die code without changing it.
/// The bar is drawn on a screen-space canvas, so the painterly filter doesn't blur it.
/// Divider lines every `segmentSize` HP = one sword slice (PlayerActions.sliceDamage = 25),
/// so with 100 HP the bar shows 4 segments = 4 slices to kill.
public class EnemyHealthBar : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private int segmentSize = 25;          // = player's sliceDamage
    [SerializeField] private int overrideMaxHealth = 0;     // > 0: give this enemy type a different max HP

    [Header("Look")]
    [SerializeField] private float heightAboveHead = 0.6f;  // metres above the enemy's pivot
    [SerializeField] private Vector2 size = new Vector2(70f, 8f);   // pixels
    [SerializeField] private bool hideWhenFull = false;
    [SerializeField] private Color fillColor = new Color(0.85f, 0.20f, 0.45f);
    [SerializeField] private Color trailColor = new Color(1.00f, 0.90f, 0.90f);
    [SerializeField] private Color backColor = new Color(0.08f, 0.05f, 0.12f, 0.85f);

    private static Canvas sharedCanvas;
    private Entity entity;
    private Camera cam;
    private RectTransform bar, fill, trail, dividers;
    private float trailValue = 1f;
    private int builtMax = -1;

    private void Start()
    {
        entity = GetComponent<Entity>();
        if (!entity || entity.Attributes == null) { Debug.LogWarning("EnemyHealthBar: no Entity/Attributes on " + name, this); enabled = false; return; }
        if (overrideMaxHealth > 0) entity.Attributes = new Attributes(overrideMaxHealth);

        if (!sharedCanvas)
        {
            var go = new GameObject("EnemyHealthBars", typeof(Canvas));
            sharedCanvas = go.GetComponent<Canvas>();
            sharedCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            sharedCanvas.sortingOrder = 50;
        }
        bar = NewRect("HP_" + name, sharedCanvas.transform, backColor);
        bar.sizeDelta = size;
        trail = NewRect("Trail", bar, trailColor);
        fill = NewRect("Fill", bar, fillColor);
        dividers = NewRect("Dividers", bar, Color.clear);
        foreach (RectTransform r in new[] { trail, fill, dividers }) Stretch(r, 1f);
    }

    private void LateUpdate()
    {
        if (!bar) return;
        if (!cam) cam = Camera.main;
        Attributes a = entity.Attributes;
        if (a.maxHealth != builtMax) BuildDividers(a.maxHealth);

        float v = Mathf.Clamp01(a.health / (float)Mathf.Max(1, a.maxHealth));
        trailValue = v > trailValue ? v : Mathf.MoveTowards(trailValue, v, Time.deltaTime * 0.8f);   // white part shrinks slowly
        fill.anchorMax = new Vector2(v, 1f);
        trail.anchorMax = new Vector2(trailValue, 1f);

        Vector3 sp = cam ? cam.WorldToScreenPoint(transform.position + Vector3.up * heightAboveHead) : Vector3.back;
        bool visible = sp.z > 0f && !(hideWhenFull && v >= 1f);
        if (bar.gameObject.activeSelf != visible) bar.gameObject.SetActive(visible);
        if (visible) bar.position = new Vector3(Mathf.Round(sp.x), Mathf.Round(sp.y), 0f);
    }

    private void BuildDividers(int max)
    {
        builtMax = max;
        foreach (Transform c in dividers) Destroy(c.gameObject);
        if (segmentSize <= 0) return;
        for (int hp = segmentSize; hp < max; hp += segmentSize)
        {
            RectTransform d = NewRect("Div", dividers, backColor);
            float x = hp / (float)max;
            d.anchorMin = new Vector2(x, 0f);
            d.anchorMax = new Vector2(x, 1f);
            d.sizeDelta = new Vector2(1.5f, 0f);
        }
    }

    private void OnDisable() { if (bar) bar.gameObject.SetActive(false); }
    private void OnDestroy() { if (bar) Destroy(bar.gameObject); }     // enemy died -> remove its bar

    private static RectTransform NewRect(string n, Transform parent, Color c)
    {
        var go = new GameObject(n, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform r, float pad)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(pad, pad);
        r.offsetMax = new Vector2(-pad, -pad);
    }
}
