using FracturedFrequencies.Inventory.UI;
using UnityEngine;
using UnityEngine.UI;
using static FracturedFrequencies.Inventory.UI.UITheme;

public class PlayerHealthHUD : MonoBehaviour
{
    private const float BarWidthRatio = 0.5f;
    private const float BarHeight = 8f;
    private const float BottomMargin = 32f;
    private const float AbilityDiamondSize = 32f;
    private const float AbilityDiamondGap = 48f;
    private const float AbilityDiamondBottomGap = 0f;
    private const float AbilitySelectionScale = 2.5f;
    private const float AbilitySelectionAnimationSpeed = 12f;
    private const int AbilitySlotCount = 4;

    private Player player;
    private PlayerActions playerActions;
    private GameObject canvasObject;
    private RectTransform canvasRect;
    private RectTransform barRect;
    private RectTransform fillRect;
    private readonly RectTransform[] abilitySlots = new RectTransform[AbilitySlotCount];
    private readonly Image[] abilityFills = new Image[AbilitySlotCount];
    private float barWidth = -1f;
    private float displayedHealthRatio = -1f;
    private bool reportedInvalidMaxHealth;

    private void Awake()
    {
        player = GetComponent<Player>();
        playerActions = GetComponent<PlayerActions>();
        Build();
    }

    private void Update()
    {
        UpdateBarWidth();
        UpdateAbilityDiamonds();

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
        BuildAbilityDiamonds();
    }

    private void BuildAbilityDiamonds()
    {
        if (playerActions == null)
        {
            Debug.LogError(
                "PlayerHealthHUD requires a PlayerActions component to show ability cooldowns.",
                this);
            return;
        }

        float bottom = BottomMargin + BarHeight + AbilityDiamondBottomGap;
        for (int i = 0; i < AbilitySlotCount; i++)
        {
            Vector2 position = GetAbilitySlotPosition(i, bottom);
            RectTransform slotRect = NewRect(
                "Ability Slot " + (i + 1),
                canvasRect);
            Place(
                slotRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                position,
                new Vector2(AbilityDiamondSize, AbilityDiamondSize));
            abilitySlots[i] = slotRect;

            Image fill = NewImage(
                "Ability Cooldown " + (i + 1),
                slotRect,
                UIShapes.Diamond,
                Color.white);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
            fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            Center(
                fill.rectTransform,
                Vector2.zero,
                new Vector2(AbilityDiamondSize, AbilityDiamondSize));
            abilityFills[i] = fill;
        }
    }

    private void UpdateAbilityDiamonds()
    {
        if (playerActions == null)
        {
            return;
        }

        int availableCount = 0;
        int firstAvailableSlot = -1;
        int lastAvailableSlot = -1;
        for (int i = 0; i < AbilitySlotCount; i++)
        {
            if (playerActions.GetAbilityInSlot(i) != null
                && playerActions.IsAbilitySlotReachable(i))
            {
                if (firstAvailableSlot < 0)
                {
                    firstAvailableSlot = i;
                }

                lastAvailableSlot = i;
                availableCount++;
            }
        }

        bool isSelecting = availableCount > 0;
        float bottom = BottomMargin + BarHeight + AbilityDiamondBottomGap;
        float animationStep = 1f
            - Mathf.Exp(-AbilitySelectionAnimationSpeed * Time.unscaledDeltaTime);
        int availableIndex = 0;
        float unavailableSize = isSelecting ? 0f : AbilityDiamondSize;
        float selectedSize = AbilityDiamondSize * AbilitySelectionScale;
        float availableGroupWidth = availableCount * selectedSize
            + Mathf.Max(0, availableCount - 1) * AbilityDiamondGap;
        float availableGroupLeft = -availableGroupWidth * 0.5f;
        float availableGroupRight = availableGroupWidth * 0.5f;

        for (int i = 0; i < AbilitySlotCount; i++)
        {
            Ability ability = playerActions.GetAbilityInSlot(i);
            bool hasAbility = ability != null;
            bool isAvailable = hasAbility
                && playerActions.IsAbilitySlotReachable(i);
            Vector2 targetPosition = GetAbilitySlotPosition(i, bottom);
            float targetScale = isAvailable
                ? AbilitySelectionScale
                : (isSelecting ? 0f : 1f);

            if (isSelecting && isAvailable)
            {
                targetPosition.x = availableGroupLeft
                    + selectedSize * 0.5f
                    + availableIndex * (selectedSize + AbilityDiamondGap);
                availableIndex++;
            }
            else if (isSelecting)
            {
                if (i < firstAvailableSlot)
                {
                    targetPosition.x = availableGroupLeft
                        - AbilityDiamondGap
                        - unavailableSize * 0.5f
                        - (firstAvailableSlot - i - 1)
                            * (unavailableSize + AbilityDiamondGap);
                }
                else if (i > lastAvailableSlot)
                {
                    targetPosition.x = availableGroupRight
                        + AbilityDiamondGap
                        + unavailableSize * 0.5f
                        + (i - lastAvailableSlot - 1)
                            * (unavailableSize + AbilityDiamondGap);
                }
            }

            abilitySlots[i].anchoredPosition = Vector2.Lerp(
                abilitySlots[i].anchoredPosition,
                targetPosition,
                animationStep);
            abilitySlots[i].localScale = Vector3.Lerp(
                abilitySlots[i].localScale,
                Vector3.one * targetScale,
                animationStep);
            abilityFills[i].enabled = hasAbility;

            if (hasAbility)
            {
                Color color = ability.PatternColor;
                color.a = 1f;
                abilityFills[i].color = color;
                abilityFills[i].fillAmount =
                    playerActions.GetAbilityCooldownProgress(i);
            }
        }
    }

    private Vector2 GetAbilitySlotPosition(int slotIndex, float bottom)
    {
        float rowWidth = AbilitySlotCount * AbilityDiamondSize
            + (AbilitySlotCount - 1) * AbilityDiamondGap;
        float rowLeft = -rowWidth * 0.5f;
        float x = rowLeft + AbilityDiamondSize * 0.5f
            + slotIndex * (AbilityDiamondSize + AbilityDiamondGap);
        float centerOffset = AbilityDiamondSize * AbilitySelectionScale * 0.5f;
        return new Vector2(x, bottom + centerOffset);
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
