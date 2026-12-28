using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Roguelike.UI
{
    internal sealed class BattleEffects : MonoBehaviour
    {
        private RectTransform layer;
        private RectTransform discardPile;
        private Font font;
        private readonly Dictionary<Image, Coroutine> deals = new Dictionary<Image, Coroutine>();
        private readonly List<Image> cards = new List<Image>();
        private readonly List<Text> numbers = new List<Text>();
        private CanvasGroup banner;
        private Text bannerTitle;
        private Coroutine fade;

        public static BattleEffects Create(Transform parent, Font font, RectTransform discardPile)
        {
            var layer = new GameObject("Battle Effects", typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(parent, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.sizeDelta = Vector2.zero;
            var effects = layer.gameObject.AddComponent<BattleEffects>();
            effects.layer = layer;
            effects.font = font;
            effects.discardPile = discardPile;
            return effects;
        }

        public void Clear()
        {
            StopAllCoroutines();
            fade = null;
            foreach (var slot in deals.Keys)
                if (slot != null) RestoreSlot(slot);
            deals.Clear();
            if (banner != null) banner.gameObject.SetActive(false);
            foreach (var card in cards) ReleaseCard(card);
            foreach (var number in numbers) number.gameObject.SetActive(false);
        }

        public void Turn(bool player, int number)
        {
            if (banner == null)
            {
                var strip = Graphic<Image>("Turn Banner", layer, new Vector2(1280, 94));
                strip.color = new Color(.06f, .035f, .02f, .72f);
                banner = strip.gameObject.AddComponent<CanvasGroup>();
                bannerTitle = Label(strip.transform, "", 32);
                bannerTitle.color = new Color(1f, .86f, .52f);
            }
            if (fade != null) StopCoroutine(fade);
            bannerTitle.text = player ? $"플레이어 턴\n<size=18>{number}번째 턴</size>" : "적 턴";
            banner.transform.SetAsLastSibling();
            banner.gameObject.SetActive(true);
            fade = StartCoroutine(FadeBanner());
        }

        private IEnumerator FadeBanner()
        {
            for (float t = 0; t < 1; t += Time.deltaTime / .85f)
            {
                banner.alpha = Mathf.Clamp01((1 - t) * 4);
                yield return null;
            }
            banner.gameObject.SetActive(false);
            fade = null;
        }

        public void Deal(Image slot, RectTransform pile, int index)
        {
            deals[slot] = StartCoroutine(DealCard(slot, pile, index));
        }

        public void StopDeal(Image slot)
        {
            if (!deals.TryGetValue(slot, out var animation)) return;
            StopCoroutine(animation);
            deals.Remove(slot);
            RestoreSlot(slot);
        }

        private static void RestoreSlot(Image slot)
        {
            slot.rectTransform.localScale = Vector3.one;
            slot.raycastTarget = true;
        }

        private IEnumerator DealCard(Image slot, RectTransform pile, int index)
        {
            var rect = slot.rectTransform;
            var destination = rect.anchoredPosition;
            slot.raycastTarget = false;
            rect.localScale = Vector3.zero;
            yield return new WaitForSeconds(.07f * index);
            Vector2 start = rect.parent.InverseTransformPoint(pile.position);
            for (float t = 0; t < 1; t += Time.deltaTime / .32f)
            {
                float progress = Mathf.SmoothStep(0, 1, t);
                rect.anchoredPosition = Vector2.Lerp(start, destination, progress);
                rect.localScale = Vector3.one * Mathf.Lerp(.35f, 1, progress);
                yield return null;
            }
            rect.anchoredPosition = destination;
            RestoreSlot(slot);
            deals.Remove(slot);
        }

        // Reuse inactive objects up to the peak number of simultaneous animations.
        private Image RentCard(string name, Vector2 size)
        {
            var card = cards.Find(item => !item.gameObject.activeSelf);
            if (card == null)
            {
                card = Graphic<Image>(name, layer, size);
                cards.Add(card);
            }
            card.name = name;
            var rect = card.rectTransform;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.SetAsLastSibling();
            card.gameObject.SetActive(true);
            return card;
        }

        private static void ReleaseCard(Image card)
        {
            card.gameObject.SetActive(false);
            card.sprite = null;
        }

        public void Discard(Image slot, int index)
        {
            if (slot.sprite == null) return;
            var card = RentCard("Discard Card", slot.rectTransform.sizeDelta);
            card.sprite = slot.sprite;
            card.rectTransform.position = slot.transform.position;
            card.rectTransform.rotation = slot.transform.rotation;
            StartCoroutine(ToDiscard(card, index * .045f));
        }

        public void PlayCard(Sprite sprite)
        {
            if (sprite == null) return;
            var card = RentCard("Played Card", new Vector2(158, 206));
            card.sprite = sprite;
            StartCoroutine(ToDiscard(card, .24f));
        }

        private IEnumerator ToDiscard(Image card, float delay)
        {
            yield return new WaitForSeconds(delay);
            var rect = card.rectTransform;
            Vector2 start = rect.anchoredPosition;
            Vector2 end = layer.InverseTransformPoint(discardPile.position);
            for (float t = 0; t < 1; t += Time.deltaTime / .3f)
            {
                float progress = Mathf.SmoothStep(0, 1, t);
                rect.anchoredPosition = Vector2.Lerp(start, end, progress);
                rect.localScale = Vector3.one * Mathf.Lerp(1, .25f, progress);
                yield return null;
            }
            ReleaseCard(card);
        }

        public void Damage(Image target, int amount)
        {
            var number = numbers.Find(item => !item.gameObject.activeSelf);
            if (number == null)
            {
                number = Label(layer, "", 72);
                number.name = "Damage";
                numbers.Add(number);
            }
            number.text = amount.ToString();
            number.transform.SetAsLastSibling();
            number.gameObject.SetActive(true);
            Vector2 center = layer.InverseTransformPoint(target.transform.position);
            StartCoroutine(AnimateDamage(number, center));
        }

        private IEnumerator AnimateDamage(Text number, Vector2 center)
        {
            var red = new Color(1, .32f, .31f);
            for (float t = 0; t < 1; t += Time.deltaTime / .78f)
            {
                float progress = Mathf.SmoothStep(0, 1, t);
                number.rectTransform.anchoredPosition = center + Vector2.Lerp(new Vector2(0, 85), new Vector2(68, -28), progress);
                number.transform.localScale = Vector3.one * Mathf.Lerp(1.55f, .68f, progress);
                var color = Color.Lerp(red, Color.white, progress);
                color.a = Mathf.Clamp01((1 - t) * 5);
                number.color = color;
                yield return null;
            }
            number.gameObject.SetActive(false);
        }

        private Text Label(Transform parent, string value, int size)
        {
            var text = Graphic<Text>("Label", parent, new Vector2(440, 145));
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = value;
            text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            return text;
        }

        private static T Graphic<T>(string name, Transform parent, Vector2 size) where T : Graphic
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            var graphic = rect.gameObject.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }
    }
}
