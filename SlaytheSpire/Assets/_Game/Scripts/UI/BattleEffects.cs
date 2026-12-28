using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Roguelike.UI
{
    internal sealed class BattleEffects
    {
        private readonly BattleHud hud;
        private readonly RectTransform layer;
        private readonly RectTransform discardPile;
        private readonly Font font;
        private readonly Dictionary<Image, Coroutine> deals = new Dictionary<Image, Coroutine>();
        private Image banner;

        public BattleEffects(BattleHud hud, Font font, RectTransform discardPile)
        {
            this.hud = hud;
            this.font = font;
            this.discardPile = discardPile;
            layer = new GameObject("Battle Effects", typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(hud.transform, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.sizeDelta = Vector2.zero;
        }

        public void Clear()
        {
            hud.StopAllCoroutines();
            foreach (var slot in deals.Keys)
                if (slot != null) RestoreSlot(slot);
            deals.Clear();
            foreach (Transform child in layer)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            banner = null;
        }

        public void Turn(bool player, int number)
        {
            if (banner != null) banner.gameObject.SetActive(false);
            banner = Graphic<Image>("Turn Banner", layer, new Vector2(1280, 94));
            banner.color = new Color(.06f, .035f, .02f, .72f);
            var title = Label(banner.transform, player ? $"플레이어 턴\n<size=18>{number}번째 턴</size>" : "적 턴", 32);
            title.color = new Color(1f, .86f, .52f);
            hud.StartCoroutine(FadeBanner(banner.gameObject.AddComponent<CanvasGroup>()));
        }

        private IEnumerator FadeBanner(CanvasGroup group)
        {
            for (float t = 0; t < 1; t += Time.deltaTime / .85f)
            {
                group.alpha = Mathf.Clamp01((1 - t) * 4);
                yield return null;
            }
            Object.Destroy(group.gameObject);
        }

        public void Deal(Image slot, RectTransform pile, int index)
        {
            deals[slot] = hud.StartCoroutine(DealCard(slot, pile, index));
        }

        public void StopDeal(Image slot)
        {
            if (!deals.TryGetValue(slot, out var animation)) return;
            hud.StopCoroutine(animation);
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

        public void Discard(Image slot, int index)
        {
            if (slot.sprite == null) return;
            var card = Graphic<Image>("Discard Card", layer, slot.rectTransform.sizeDelta);
            card.sprite = slot.sprite;
            card.rectTransform.position = slot.transform.position;
            card.rectTransform.rotation = slot.transform.rotation;
            hud.StartCoroutine(ToDiscard(card, index * .045f));
        }

        public void PlayCard(Sprite sprite)
        {
            if (sprite == null) return;
            var card = Graphic<Image>("Played Card", layer, new Vector2(158, 206));
            card.sprite = sprite;
            hud.StartCoroutine(ToDiscard(card, .24f));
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
            Object.Destroy(card.gameObject);
        }

        public void Damage(Image target, int amount)
        {
            var number = Label(layer, amount.ToString(), 72);
            number.name = "Damage";
            Vector2 center = layer.InverseTransformPoint(target.transform.position);
            hud.StartCoroutine(AnimateDamage(number, center));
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
            Object.Destroy(number.gameObject);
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
