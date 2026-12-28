using System;
using System.Collections.Generic;
using System.Text;
using Roguelike.Cards;
using Roguelike.Combat;
using Roguelike.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Roguelike.UI
{
    public sealed class BattleHud : MonoBehaviour
    {
        [SerializeField] private BattleSetup battle;
        [SerializeField] private RunState run;
        [SerializeField] private Text playerName;
        [SerializeField] private Text characterName;
        [SerializeField] private Text health;
        [SerializeField] private Text gold;
        [SerializeField] private Text floor;
        [SerializeField] private Text deckCount;
        [SerializeField] private Text drawCount;
        [SerializeField] private Text discardCount;
        [SerializeField] private GameObject popup;
        [SerializeField] private Text popupTitle;
        [SerializeField] private Text popupBody;
        [SerializeField] private GameObject settings;
        [SerializeField] private Toggle fullscreen;
        [SerializeField] private Slider volume;
        [SerializeField] private Button[] potionButtons;
        private PlayerBattleState observedPlayer;
        private CardPileState observedPiles;
        private BattleHandView handView;
        private BattleEffects effects;

        private void OnEnable()
        {
            battle.Initialized += BindBattle;
            battle.CardPlayed += ShowPlayedCard;
            battle.DamageShown += ShowDamage;
            run.Changed += Refresh;
            BindBattle();
        }
        private void OnDisable()
        {
            handView?.HidePreview();
            battle.Initialized -= BindBattle;
            battle.CardPlayed -= ShowPlayedCard;
            battle.DamageShown -= ShowDamage;
            run.Changed -= Refresh;
            UnbindBattle();
            handView?.Render(Array.Empty<string>());
            effects?.Clear();
        }
        public void BindBattle()
        {
            UnbindBattle();
            if (Application.isPlaying)
            {
                if (effects == null)
                    effects = BattleEffects.Create(transform, popupBody.font, (RectTransform)transform.Find("DiscardPile"));
                effects.Clear();
            }
            observedPlayer = battle.Player;
            observedPiles = battle.Piles;
            if (observedPlayer != null) observedPlayer.Combatant.Changed += RefreshHealth;
            if (observedPiles != null) observedPiles.Changed += RefreshPiles;
            Refresh();
            RefreshPiles();
        }
        private void UnbindBattle()
        {
            if (observedPlayer != null) observedPlayer.Combatant.Changed -= RefreshHealth;
            if (observedPiles != null) observedPiles.Changed -= RefreshPiles;
            observedPlayer = null;
            observedPiles = null;
        }
        private void RefreshHealth()
        {
            health.text = observedPlayer == null ? "--/--"
                : $"{observedPlayer.Combatant.CurrentHealth}/{observedPlayer.Combatant.MaxHealth}";
        }
        public void Refresh()
        {
            RefreshHealth();
            playerName.text = run.PlayerName;
            characterName.text = battle.CharacterName;
            gold.text = run.Gold.ToString();
            floor.text = run.Floor.ToString();
            deckCount.text = run.Deck.Count.ToString();
            for (int i = 0; i < potionButtons.Length; i++)
            {
                var label = potionButtons[i].GetComponentInChildren<Text>();
                bool occupied = i < run.PotionSlots && !string.IsNullOrEmpty(run.GetPotion(i));
                label.text = occupied ? "●" : "";
                potionButtons[i].GetComponent<Image>().color = occupied ? new Color(.75f, .4f, .85f) : Color.white;
            }
        }
        private void RefreshPiles()
        {
            drawCount.text = (observedPiles?.DrawPile.Count ?? 0).ToString();
            discardCount.text = (observedPiles?.DiscardPile.Count ?? 0).ToString();
            handView ??= new BattleHandView(transform, popupBody.font, battle, effects);
            handView.Render(observedPiles?.Hand ?? Array.Empty<string>());
        }

        private void ShowPlayedCard(CardDefinition card) => effects?.PlayCard(card.Image);
        private void ShowDamage(Image target, int amount) => effects?.Damage(target, amount);

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) handView?.HidePreview();
        }

        public void ShowMap() => Show("지도", $"1막 · {run.Floor}층\n\n아직 생성된 경로가 없습니다.");
        public void ShowDeck() => Show("전체 카드", CardList(run.Deck));
        public void ShowDraw() => Show("뽑을 카드", CardList(observedPiles?.DrawPile ?? Array.Empty<string>()));
        public void ShowDiscard() => Show("버린 카드", CardList(observedPiles?.DiscardPile ?? Array.Empty<string>()));
        public void ShowPotion(int slot)
        {
            string value = slot < run.PotionSlots ? run.GetPotion(slot) : "";
            Show("포션 가방", string.IsNullOrEmpty(value) ? "빈 포션 슬롯입니다." : value);
        }
        public void ShowSettings()
        {
            Show("설정", "");
            settings.SetActive(true);
            fullscreen.SetIsOnWithoutNotify(Screen.fullScreen);
            volume.SetValueWithoutNotify(AudioListener.volume);
        }
        public void SetFullscreen(bool value) => Screen.fullScreen = value;
        public void SetVolume(float value) => AudioListener.volume = Mathf.Clamp01(value);
        public void ClosePopup() => popup.SetActive(false);
        private void Show(string title, string body)
        {
            handView?.HidePreview();
            popupTitle.text = title;
            popupBody.text = body;
            settings.SetActive(false);
            popup.SetActive(true);
            popup.transform.SetAsLastSibling();
        }
        private string CardList(IReadOnlyList<string> cards)
        {
            if (cards.Count == 0) return "카드가 없습니다.";
            var counts = new Dictionary<string, int>();
            for (int i = 0; i < cards.Count; i++)
            {
                string id = cards[i];
                counts[id] = counts.TryGetValue(id, out int count) ? count + 1 : 1;
            }
            var text = new StringBuilder($"총 {cards.Count}장\n\n");
            foreach (var entry in counts)
                text.AppendLine($"{battle.FindCard(entry.Key)?.DisplayName ?? RunState.CardName(entry.Key)}  × {entry.Value}");
            return text.ToString();
        }
    }
}
