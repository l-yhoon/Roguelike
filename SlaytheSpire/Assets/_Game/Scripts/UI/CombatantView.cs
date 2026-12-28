using Roguelike.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Roguelike.UI
{
    public sealed class CombatantView : MonoBehaviour
    {
        [SerializeField] private Image portrait;
        [SerializeField] private Text nameLabel;
        [SerializeField] private Text healthLabel;
        [SerializeField] private Image healthFill;
        [SerializeField] private Text blockLabel;
        private CombatantState state;
        public CombatantState State => state;
        public Outline TargetOutline { get; private set; }
        public bool Contains(Vector2 position, Camera camera) =>
            state != null && state.CurrentHealth > 0 && portrait.isActiveAndEnabled
            && RectTransformUtility.RectangleContainsScreenPoint(portrait.rectTransform, position, camera);
        private Color healthColor;
        private Text statusHelp;
        private void Awake()
        {
            healthColor = healthFill.color;
            TargetOutline = portrait.GetComponent<Outline>();
            if (TargetOutline == null) TargetOutline = portrait.gameObject.AddComponent<Outline>();
            TargetOutline.effectDistance = new Vector2(3, 3);
            TargetOutline.effectColor = new Color(1f, .8f, .26f, .95f);
            TargetOutline.enabled = false;
        }
        public Image Portrait => portrait;
        private Sprite boundsSprite;
        private Vector2 visibleMin;
        private Vector2 visibleMax;

        // Use the sprite mesh bounds, not the top of the Image's padded rectangle.
        // Tight sprites exclude transparent padding; trimmed full-rect sprites also work.
        public bool TryGetHeadPosition(out Vector3 worldPosition)
        {
            worldPosition = default;
            if (portrait == null || !portrait.isActiveAndEnabled || portrait.sprite == null) return false;
            Sprite sprite = portrait.sprite;
            if (boundsSprite != sprite)
            {
                boundsSprite = sprite;
                visibleMin = Vector2.one;
                visibleMax = Vector2.zero;
                Vector2 size = sprite.rect.size;
                foreach (Vector2 vertex in sprite.vertices)
                {
                    Vector2 pixel = vertex * sprite.pixelsPerUnit + sprite.pivot;
                    Vector2 normalized = new Vector2(pixel.x / size.x, pixel.y / size.y);
                    visibleMin = Vector2.Min(visibleMin, normalized);
                    visibleMax = Vector2.Max(visibleMax, normalized);
                }
            }
            RectTransform rectTransform = portrait.rectTransform;
            Rect rect = rectTransform.rect;
            Vector2 drawn = rect.size;
            if (portrait.preserveAspect)
            {
                float fit = Mathf.Min(rect.width / sprite.rect.width, rect.height / sprite.rect.height);
                drawn = sprite.rect.size * fit;
            }
            Vector2 origin = rect.min + Vector2.Scale(rect.size - drawn, rectTransform.pivot);
            Vector2 head = origin + Vector2.Scale(drawn,
                new Vector2((visibleMin.x + visibleMax.x) * .5f, visibleMax.y));
            worldPosition = rectTransform.TransformPoint(head);
            return true;
        }

        public void Bind(string displayName, Sprite sprite, CombatantState nextState)
        {
            Unbind();
            state = nextState;
            nameLabel.text = displayName;
            portrait.sprite = sprite;
            portrait.enabled = sprite != null;
            if (Application.isPlaying && statusHelp == null) CreateStatusHelp();
            state.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            healthLabel.text = $"{state.CurrentHealth} / {state.MaxHealth}";
            healthFill.fillAmount = (float)state.CurrentHealth / state.MaxHealth;
            var bar = (RectTransform)healthFill.transform.parent;
            if (Application.isPlaying)
                healthFill.color = state.Block > 0 ? new Color(.37f, .68f, 1) : healthColor;
            blockLabel.rectTransform.anchoredPosition = bar.anchoredPosition + new Vector2(0, 25);
            blockLabel.font = healthLabel.font;
            blockLabel.fontSize = 16;
            string block = state.Block > 0 ? $"<color=#9CDEFF>방어도 {state.Block}</color>" : "";
            string vulnerable = state.VulnerableTurns > 0 ? $"<color=#FFAB9E>취약 {state.VulnerableTurns}</color>" : "";
            string weak = state.WeakTurns > 0 ? $"<color=#E1BCFF>약화 {state.WeakTurns}</color>" : "";
            string strength = state.Strength > 0 ? $"<color=#FFDB80>힘 {state.Strength}</color>" : "";
            blockLabel.text = $"{block}  {vulnerable}  {weak}  {strength}".Trim();
            blockLabel.raycastTarget = blockLabel.text.Length > 0;
            if (statusHelp == null) return;
            if (!blockLabel.raycastTarget) statusHelp.transform.parent.gameObject.SetActive(false);
            statusHelp.text = (
                (state.Block > 0 ? $"방어도 · 피해를 최대 {state.Block} 흡수합니다.\n" : "") +
                (state.VulnerableTurns > 0 ? $"취약 · 받는 공격 피해 50% 증가 ({state.VulnerableTurns}턴)\n" : "") +
                (state.WeakTurns > 0 ? $"약화 · 주는 공격 피해 25% 감소 ({state.WeakTurns}턴)\n" : "") +
                (state.Strength > 0 ? $"힘 · 전투 중 공격 피해 {state.Strength} 증가" : "")).TrimEnd();
            statusHelp.transform.parent.GetComponent<RectTransform>().sizeDelta =
                new Vector2(324, statusHelp.preferredHeight + 24);
        }

        private void CreateStatusHelp()
        {
            var panel = new GameObject("Status Help", typeof(RectTransform)).AddComponent<Image>();
            panel.transform.SetParent(blockLabel.transform, false);
            panel.rectTransform.pivot = new Vector2(.5f, 0);
            panel.rectTransform.anchoredPosition = new Vector2(0, 18);
            panel.color = new Color(.08f, .12f, .14f, .97f);
            panel.raycastTarget = false;
            statusHelp = new GameObject("Description", typeof(RectTransform)).AddComponent<Text>();
            statusHelp.transform.SetParent(panel.transform, false);
            statusHelp.rectTransform.anchorMin = Vector2.zero;
            statusHelp.rectTransform.anchorMax = Vector2.one;
            statusHelp.rectTransform.sizeDelta = new Vector2(-24, -16);
            statusHelp.font = healthLabel.font;
            statusHelp.fontSize = 16;
            statusHelp.alignment = TextAnchor.MiddleLeft;
            statusHelp.raycastTarget = false;
            panel.gameObject.SetActive(false);
            var trigger = blockLabel.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => panel.gameObject.SetActive(blockLabel.raycastTarget));
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => panel.gameObject.SetActive(false));
            trigger.triggers.Add(enter);
            trigger.triggers.Add(exit);
        }

        public void Unbind()
        {
            if (TargetOutline != null) TargetOutline.enabled = false;
            if (statusHelp != null) statusHelp.transform.parent.gameObject.SetActive(false);
            if (state != null) state.Changed -= Refresh;
            state = null;
        }

        private void OnDestroy() => Unbind();
    }
}
