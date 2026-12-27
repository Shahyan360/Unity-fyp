using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the home-screen world picker quiet until the learner asks for it,
/// then reveals it with a short, staggered motion that feels intentional.
/// </summary>
public sealed class HomeScenarioPanel : MonoBehaviour
{
    private readonly List<RectTransform> cards = new List<RectTransform>();
    private readonly List<Vector3> cardScales = new List<Vector3>();
    private CanvasGroup panelGroup;
    private RectTransform panelRect;
    private RectTransform revealRect;
    private TMP_Text revealLabel;
    private bool isOpen;
    private float animation;
    private float targetAnimation;
    private float eased;
    private RectTransform hudGroup;
    private CanvasGroup companion;
    private CanvasGroup portalChip;
    private TMP_Text portalText;

    public bool IsOpen => isOpen;

    public void Initialize(RectTransform panel, Button revealButton)
    {
        panelRect = panel;
        panelGroup = panel != null ? panel.GetComponent<CanvasGroup>() : null;
        revealRect = revealButton != null ? revealButton.transform as RectTransform : null;
        revealLabel = revealButton != null ? revealButton.GetComponentInChildren<TMP_Text>() : null;

        if (revealButton != null)
        {
            revealButton.onClick.RemoveListener(Toggle);
            revealButton.onClick.AddListener(Toggle);
        }

        SetClosedImmediate();
    }

    /// <summary>
    /// Hub layout: the picker hangs below the top-left group (whose height changes with the text size),
    /// the guide's panel steps aside while the picker is open, and the portal chip shows only with a prompt.
    /// </summary>
    public void Arrange(RectTransform topLeftGroup, CanvasGroup companionPanel, CanvasGroup portalPrompt, TMP_Text portalLabel)
    {
        hudGroup = topLeftGroup;
        companion = companionPanel;
        portalChip = portalPrompt;
        portalText = portalLabel;
    }

    public void RegisterCard(RectTransform card)
    {
        if (card == null || cards.Contains(card)) return;
        cards.Add(card);
        cardScales.Add(card.localScale);
        card.localScale = Vector3.one * 0.84f;
    }

    public void Toggle()
    {
        if (isOpen) Hide();
        else Reveal();
    }

    public void Reveal()
    {
        isOpen = true;
        targetAnimation = 1f;
        if (panelGroup != null)
        {
            panelGroup.interactable = true;
            panelGroup.blocksRaycasts = true;
        }
        if (revealLabel != null) revealLabel.text = "Close worlds";
    }

    public void Hide()
    {
        isOpen = false;
        targetAnimation = 0f;
        if (revealLabel != null) revealLabel.text = "Choose a world";
    }

    private void SetClosedImmediate()
    {
        isOpen = false;
        animation = 0f;
        targetAnimation = 0f;
        if (panelGroup != null)
        {
            panelGroup.alpha = 0f;
            panelGroup.interactable = false;
            panelGroup.blocksRaycasts = false;
        }
        if (panelRect != null) panelRect.localScale = Vector3.one * 0.965f;
        if (revealLabel != null) revealLabel.text = "Choose a world";
        for (int i = 0; i < cards.Count; i++) cards[i].localScale = Vector3.one * 0.84f;
    }

    private void Update()
    {
        float speed = isOpen ? 5.4f : 7.4f;
        animation = LumenAccessibility.ReducedMotion?targetAnimation:Mathf.MoveTowards(animation, targetAnimation, Time.unscaledDeltaTime * speed);
        eased = animation * animation * (3f - 2f * animation);

        if (panelGroup != null)
        {
            panelGroup.alpha = eased;
            panelGroup.interactable = isOpen && eased > 0.92f;
            panelGroup.blocksRaycasts = isOpen || eased > 0.02f;
        }
        if (panelRect != null) panelRect.localScale = Vector3.Lerp(Vector3.one * 0.965f, Vector3.one, eased);
        if (revealRect != null)
        {
            float pulse = LumenAccessibility.ReducedMotion?1f:1f + Mathf.Sin(Time.unscaledTime * 2.1f) * (isOpen ? 0.006f : 0.018f);
            revealRect.localScale = Vector3.one * pulse;
        }

        for (int i = 0; i < cards.Count; i++)
        {
            float cardProgress = Mathf.Clamp01((eased - i * 0.08f) / 0.84f);
            cardProgress = cardProgress * cardProgress * (3f - 2f * cardProgress);
            cards[i].localScale = Vector3.Lerp(Vector3.one * 0.84f, cardScales[i], cardProgress);
        }
    }

    private void LateUpdate()
    {
        var parent = panelRect != null ? panelRect.parent as RectTransform : null;
        if (parent != null && hudGroup != null)
        {
            // Below the group with a 12-unit gap, above the microphone pill, and never taller than the cards need.
            float top = LumenUiStyle.Margin + hudGroup.rect.height + 12f;
            float height = Mathf.Clamp(parent.rect.height * 0.87f - top, 200f, 340f);
            var max = new Vector2(0f, -top);
            var min = new Vector2(LumenUiStyle.Margin, -top - height);
            if (panelRect.offsetMax != max || panelRect.offsetMin != min)
            {
                panelRect.offsetMax = max;
                panelRect.offsetMin = min;
            }
        }
        if (companion != null)
        {
            float shown = 1f - eased;
            companion.alpha = shown;
            companion.interactable = companion.blocksRaycasts = shown > 0.5f;
        }
        if (portalChip != null)
        {
            bool show = !isOpen && portalText != null && !string.IsNullOrEmpty(portalText.text);
            portalChip.alpha = LumenAccessibility.ReducedMotion ? (show ? 1f : 0f)
                : Mathf.MoveTowards(portalChip.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        }
    }
}
