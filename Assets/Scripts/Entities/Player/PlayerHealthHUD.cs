using FracturedFrequencies.Inventory.UI;
using UnityEngine;
using UnityEngine.UI;
using static FracturedFrequencies.Inventory.UI.UITheme;

public class PlayerHealthHUD : MonoBehaviour
{
    private const float BarWidthRatio = 0.5f;
    private const float BarHeight = 8f;
    private const float BottomMargin = 32f;

    private Player player;
    private GameObject canvasObject;
    private RectTransform canvasRect;
    private RectTransform barRect;
    private RectTransform fillRect;
    private float barWidth = -1f;
    private float displayedHealthRatio = -1f;
    private bool reportedInvalidMaxHealth;

    private void Awake()
    {
        player = GetComponent<Player>();
        Build();
    }

    private void Update()
    {
        UpdateBarWidth();

        int maxHealth = player.Attributes.maxHealth;
        if (maxHealth <= 0)
        {
            if (!reportedInvalidMaxHealth)
            {
                Debug.LogError("PlayerHealthHUD requires max health to be greater than zero.", player);
                reportedInvalidMaxHealth = true;
            }

            return;
        }

        float healthRatio = Mathf.Clamp01((float)player.Attributes.health / maxHealth);
        if (Mathf.Approximately(healthRatio, displayedHealthRatio))
        {
            return;
        }

        displayedHealthRatio = healthRatio;
        fillRect.sizeDelta = new Vector2(barWidth * healthRatio, BarHeight);
    }

    private void Build()
    {
        Camera uiCamera = Camera.main;
        if (uiCamera == null)
        {
            Debug.LogError("PlayerHealthHUD requires an active camera tagged MainCamera.", this);
            enabled = false;
            return;
        }

        Canvas canvas = NewCanvas("PlayerHealthUI", null, 50, false);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = uiCamera;
        canvas.planeDistance = uiCamera.nearClipPlane + 0.01f;
        canvasObject = canvas.gameObject;
        canvasRect = canvas.GetComponent<RectTransform>();

        barRect = NewRect("Health Bar", canvas.transform);
        Place(
            barRect,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, BottomMargin),
            new Vector2(0f, BarHeight));

        RawImage background = NewRaw("Health Background", barRect, null, Color.black);
        RectTransform backgroundRect = background.rectTransform;
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;

        RawImage fill = NewRaw("Health Fill", barRect, null, Color.red);
        fillRect = fill.rectTransform;
        fillRect.anchorMin = new Vector2(0.5f, 0.5f);
        fillRect.anchorMax = new Vector2(0.5f, 0.5f);
        fillRect.pivot = new Vector2(0.5f, 0.5f);
        fillRect.anchoredPosition = Vector2.zero;
        fillRect.sizeDelta = new Vector2(0f, BarHeight);
        UpdateBarWidth();
    }

    private void UpdateBarWidth()
    {
        float width = canvasRect.rect.width * BarWidthRatio;
        if (Mathf.Approximately(width, barWidth))
        {
            return;
        }

        barWidth = width;
        barRect.sizeDelta = new Vector2(barWidth, BarHeight);
        fillRect.sizeDelta = new Vector2(
            barWidth * Mathf.Max(0f, displayedHealthRatio),
            BarHeight);
    }

    private void OnDestroy()
    {
        if (canvasObject != null)
        {
            Destroy(canvasObject);
        }
    }
}
