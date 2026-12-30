using System;
using System.Collections.Generic;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        private sealed class FloatingCombatPopup
        {
            public Label Label;
            public Vector3 WorldIso;
            public float StartTime;
            public float Duration;
            public bool Active;
        }

        private const int MaxCombatPopups = 16;
        private VisualElement combatPopupLayer;
        private readonly List<FloatingCombatPopup> combatPopups = new List<FloatingCombatPopup>(MaxCombatPopups);
        private int combatPopupCursor;

        // Compact top-right early-game milestone tracker & alert pills
        private VisualElement growthCard;
        private VisualElement growthBody;
        private Button growthToggleBtn;
        private Label growthTitleLbl;
        private Label growthHintLbl;
        private Label growthRewardLbl;
        private Button growthActionBtn;
        private Button envoyAlertBtn;
        private Button boonAlertBtn;
        private bool growthCollapsed;
        private int lastDisplayedMilestone = -1;
        private string currentMilestoneActionTag = "build";

        // Royal Envoy Diplomatic Incident Modal
        private VisualElement incidentCurtain;
        private VisualElement incidentCard;
        private bool IncidentModalOpen { get { return incidentCurtain != null && incidentCurtain.style.display.value == DisplayStyle.Flex; } }

        // 3-Choice Ancient Relic Boon Modal
        private VisualElement boonCurtain;
        private VisualElement boonCard;
        private bool BoonModalOpen { get { return boonCurtain != null && boonCurtain.style.display.value == DisplayStyle.Flex; } }

        internal bool ProgressionModalOpen { get { return IncidentModalOpen || BoonModalOpen; } }

        private void InitializeProgressionPresentation()
        {
            var root = hud.Root;

            // 1) Floating world-space combat numbers layer (pickingMode = Ignore, beneath modals)
            combatPopupLayer = new VisualElement { name = "combat-popup-layer", pickingMode = PickingMode.Ignore };
            combatPopupLayer.style.position = Position.Absolute;
            combatPopupLayer.style.left = 0;
            combatPopupLayer.style.right = 0;
            combatPopupLayer.style.top = 0;
            combatPopupLayer.style.bottom = 0;
            root.Insert(root.IndexOf(root.Q("top-bar")), combatPopupLayer);

            for (int i = 0; i < MaxCombatPopups; i++)
            {
                var lbl = new Label { pickingMode = PickingMode.Ignore };
                lbl.style.position = Position.Absolute;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.fontSize = 15;
                lbl.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 1f, color = new Color(0f, 0f, 0f, 0.92f) };
                lbl.style.display = DisplayStyle.None;
                combatPopupLayer.Add(lbl);
                combatPopups.Add(new FloatingCombatPopup { Label = lbl });
            }

            if (view != null)
            {
                view.OnCombatFeedback = HandleCombatFeedbackPopup;
            }

            // 2) Compact collapsible Growth Milestone Card tucked cleanly below the top realm bar (no overlap!)
            var rightDock = new VisualElement { name = "progression-right-dock", pickingMode = PickingMode.Ignore };
            rightDock.style.position = Position.Absolute;
            rightDock.style.top = 104;
            rightDock.style.right = 10;
            rightDock.style.width = 256;
            rightDock.style.alignItems = Align.FlexEnd;

            growthCard = new VisualElement { name = "growth-guide-card" };
            growthCard.style.width = 256;
            growthCard.style.backgroundColor = new Color(0.06f, 0.11f, 0.14f, 0.92f);
            Color goldBorder = new Color(0.76f, 0.64f, 0.36f, 0.90f);
            growthCard.style.borderTopWidth = growthCard.style.borderBottomWidth = growthCard.style.borderLeftWidth = growthCard.style.borderRightWidth = 1;
            growthCard.style.borderTopColor = growthCard.style.borderBottomColor = growthCard.style.borderLeftColor = growthCard.style.borderRightColor = goldBorder;
            growthCard.style.borderTopLeftRadius = growthCard.style.borderTopRightRadius = growthCard.style.borderBottomLeftRadius = growthCard.style.borderBottomRightRadius = 4;
            growthCard.style.paddingLeft = 10;
            growthCard.style.paddingRight = 10;
            growthCard.style.paddingTop = 6;
            growthCard.style.paddingBottom = 7;

            var gHead = new VisualElement();
            gHead.style.flexDirection = FlexDirection.Row;
            gHead.style.justifyContent = Justify.SpaceBetween;
            gHead.style.alignItems = Align.Center;

            growthTitleLbl = new Label("왕국 성장 목표");
            growthTitleLbl.style.fontSize = 13;
            growthTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            growthTitleLbl.style.color = new Color(1f, 0.88f, 0.50f);
            growthTitleLbl.style.flexShrink = 1;

            growthToggleBtn = new Button(() =>
            {
                growthCollapsed = !growthCollapsed;
                RefreshProgressionHud(Time.unscaledTime);
            }) { name = "growth-guide-toggle", text = "접기" };
            growthToggleBtn.style.fontSize = 11;
            growthToggleBtn.style.height = 20;
            growthToggleBtn.style.paddingLeft = 6;
            growthToggleBtn.style.paddingRight = 6;
            growthToggleBtn.style.backgroundColor = new Color(0.14f, 0.22f, 0.26f, 0.95f);
            growthToggleBtn.style.color = new Color(0.90f, 0.94f, 0.92f);
            gHead.Add(growthTitleLbl);
            gHead.Add(growthToggleBtn);
            growthCard.Add(gHead);

            growthBody = new VisualElement();
            growthBody.style.marginTop = 4;
            growthHintLbl = new Label { name = "growth-guide-hint" };
            growthHintLbl.style.fontSize = 12;
            growthHintLbl.style.color = new Color(0.88f, 0.95f, 0.92f);
            growthHintLbl.style.whiteSpace = WhiteSpace.Normal;
            growthRewardLbl = new Label();
            growthRewardLbl.style.fontSize = 11;
            growthRewardLbl.style.color = new Color(0.68f, 0.94f, 0.72f);
            growthRewardLbl.style.marginTop = 3;

            growthActionBtn = ActionKey("바로 실행", "growth-guide-action", ExecuteMilestoneShortcut);
            growthActionBtn.style.marginTop = 5;
            growthActionBtn.style.height = 24;
            growthActionBtn.style.fontSize = 12;

            growthBody.Add(growthHintLbl);
            growthBody.Add(growthRewardLbl);
            growthBody.Add(growthActionBtn);
            growthCard.Add(growthBody);
            rightDock.Add(growthCard);

            // 3) Diplomatic Envoy & Relic Boon Alert Pills
            envoyAlertBtn = ActionKey("외교 사절 도착! (클릭)", "envoy-alert-pill", OpenDiplomaticIncidentModal);
            envoyAlertBtn.style.marginTop = 6;
            envoyAlertBtn.style.width = 220;
            // Long leader names wrap onto a second line instead of being cut off.
            envoyAlertBtn.style.whiteSpace = WhiteSpace.Normal;
            envoyAlertBtn.style.height = StyleKeyword.Auto;
            envoyAlertBtn.style.minHeight = 44;
            envoyAlertBtn.style.backgroundColor = new Color(0.38f, 0.25f, 0.08f, 0.96f);
            envoyAlertBtn.style.color = new Color(.96f, .93f, .8f);
            envoyAlertBtn.style.display = DisplayStyle.None;
            rightDock.Add(envoyAlertBtn);

            boonAlertBtn = ActionKey("고대 유물 축복 선택!", "boon-alert-pill", OpenRelicBoonModal);
            boonAlertBtn.style.marginTop = 6;
            boonAlertBtn.style.width = 220;
            boonAlertBtn.style.backgroundColor = new Color(0.10f, 0.30f, 0.38f, 0.96f);
            boonAlertBtn.style.color = new Color(.96f, .93f, .8f);
            boonAlertBtn.style.display = DisplayStyle.None;
            rightDock.Add(boonAlertBtn);

            root.Insert(root.IndexOf(root.Q("game-menu-popup")), rightDock);

            // 4) Diplomatic Incident Modal & Relic Boon Modal (above HUD)
            incidentCurtain = CreateProgressionCurtain("diplomatic-incident-modal", CloseProgressionModals, out incidentCard);
            root.Add(incidentCurtain);

            boonCurtain = CreateProgressionCurtain("kingdom-boon-modal", CloseProgressionModals, out boonCard);
            root.Add(boonCurtain);
        }

        private VisualElement CreateProgressionCurtain(string name, Action onClose, out VisualElement card)
        {
            var curtain = new VisualElement { name = name, focusable = true };
            curtain.style.position = Position.Absolute;
            curtain.style.left = curtain.style.right = curtain.style.top = curtain.style.bottom = 0;
            curtain.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.80f);
            curtain.style.alignItems = Align.Center;
            curtain.style.justifyContent = Justify.Center;
            curtain.style.display = DisplayStyle.None;
            curtain.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Escape) onClose();
                e.StopPropagation();
            });

            card = new VisualElement();
            card.style.width = 640;
            card.style.maxWidth = Length.Percent(92);
            card.style.paddingLeft = 24;
            card.style.paddingRight = 24;
            card.style.paddingTop = 18;
            card.style.paddingBottom = 18;
            PrototypeHud.ApplyNineSlice(card, Resources.Load<Texture2D>("CrownFrame"), 21);
            curtain.Add(card);
            return curtain;
        }

        private void CloseProgressionModals()
        {
            if (incidentCurtain != null) incidentCurtain.style.display = DisplayStyle.None;
            if (boonCurtain != null) boonCurtain.style.display = DisplayStyle.None;
            hud.Root.Q("world-input")?.Focus();
        }

        private void ExecuteMilestoneShortcut()
        {
            switch (currentMilestoneActionTag)
            {
                case "build": ToggleCodex("buildings"); break;
                case "tech": ToggleCodex("tech"); break;
                case "wave":
                case "grail": if (grailModal != null) grailModal.Open(); break;
                case "diplomacy": if (overlay != null) overlay.Open("diplomacy"); break;
                default: OpenEconomy(0); break;
            }
        }

        internal void OpenDiplomaticIncidentModal()
        {
            if (world == null || !world.HasDirector || world.Director.Progression == null || !world.Director.Progression.HasPendingIncident)
                return;
            CloseProgressionModals();
            input.OnFocusLost();

            DiplomaticIncidentSnapshot inc = world.Director.Progression.ActiveIncident;
            DiplomaticIncidentKind kind = (DiplomaticIncidentKind)inc.Kind;
            DiplomaticIncidentOption[] options = KingdomProgressionSystem.GetIncidentOptions(kind);

            incidentCard.Clear();
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center;
            head.Add(Caption("왕실 외교 사절 · " + inc.Title, 20, true));
            head.Add(ActionKey("나중에 (Esc)", "incident-close", CloseProgressionModals));
            incidentCard.Add(head);

            string badge = inc.LeaderName + "  ·  성격: " + KingdomProgressionSystem.PersonalityVoiceLabel(inc.Personality);
            var sub = Caption(badge, 14, false);
            sub.style.color = new Color(0.68f, 0.90f, 0.98f);
            sub.style.marginTop = 8;
            incidentCard.Add(sub);

            var quoteBox = new VisualElement();
            quoteBox.style.marginTop = 10;
            quoteBox.style.marginBottom = 14;
            quoteBox.style.paddingLeft = 14;
            quoteBox.style.paddingRight = 14;
            quoteBox.style.paddingTop = 10;
            quoteBox.style.paddingBottom = 10;
            quoteBox.style.backgroundColor = new Color(0.05f, 0.09f, 0.12f, 0.92f);
            var quote = new Label(inc.Dialogue);
            quote.style.fontSize = 15;
            quote.style.color = new Color(0.96f, 0.95f, 0.88f);
            quote.style.whiteSpace = WhiteSpace.Normal;
            quoteBox.Add(quote);
            incidentCard.Add(quoteBox);

            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var opt = options[i];
                var btn = ActionKey(opt.Label + "   —   " + opt.EffectPreview, "incident-choice-" + idx, () =>
                {
                    string msg;
                    bool ok = world.TryResolveDiplomaticIncident(idx, out msg);
                    hud.ShowNotice(msg, !ok, Time.unscaledTime);
                    if (ok)
                    {
                        CloseProgressionModals();
                        RefreshProgressionHud(Time.unscaledTime);
                    }
                });
                btn.style.marginBottom = 8;
                btn.style.minHeight = 36;
                incidentCard.Add(btn);
            }

            incidentCurtain.style.display = DisplayStyle.Flex;
            incidentCurtain.Focus();
        }

        internal void OpenRelicBoonModal()
        {
            if (world == null || !world.HasDirector || world.Director.Progression == null || !world.Director.Progression.HasPendingBoonOffer)
                return;
            CloseProgressionModals();
            input.OnFocusLost();

            boonCard.Clear();
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center;
            head.Add(Caption("고대 유물 축복 · 3가지 중 1가지 선택", 20, true));
            head.Add(ActionKey("나중에 (Esc)", "boon-close", CloseProgressionModals));
            boonCard.Add(head);

            var sub = Caption("보스 격퇴와 왕국 성취로 해금된 영구 축복입니다. 선택한 축복은 중첩됩니다.", 13, false);
            sub.style.color = new Color(0.76f, 0.92f, 0.88f);
            sub.style.marginTop = 6;
            sub.style.marginBottom = 12;
            boonCard.Add(sub);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                KingdomBoonKind boon = world.Director.Progression.GetOfferedBoon(i);
                var box = new VisualElement();
                box.style.width = 186;
                box.style.paddingLeft = 10;
                box.style.paddingRight = 10;
                box.style.paddingTop = 10;
                box.style.paddingBottom = 10;
                box.style.backgroundColor = new Color(0.06f, 0.12f, 0.16f, 0.96f);
                box.style.borderTopWidth = box.style.borderBottomWidth = box.style.borderLeftWidth = box.style.borderRightWidth = 1;
                box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = new Color(0.84f, 0.72f, 0.42f);

                var bName = Caption(KingdomProgressionSystem.BoonName(boon), 16, true);
                var bDesc = new Label(KingdomProgressionSystem.BoonDescription(boon));
                bDesc.style.fontSize = 13;
                bDesc.style.color = new Color(0.88f, 0.95f, 0.92f);
                bDesc.style.whiteSpace = WhiteSpace.Normal;
                bDesc.style.marginTop = 8;
                bDesc.style.marginBottom = 10;
                bDesc.style.flexGrow = 1;

                var pickBtn = ActionKey("이 축복 선택", "boon-choice-" + slot, () =>
                {
                    string msg;
                    bool ok = world.TryPickKingdomBoon(slot, out msg);
                    hud.ShowNotice(msg, !ok, Time.unscaledTime);
                    if (ok)
                    {
                        CloseProgressionModals();
                        RefreshProgressionHud(Time.unscaledTime);
                    }
                });
                box.Add(bName);
                box.Add(bDesc);
                box.Add(pickBtn);
                row.Add(box);
            }
            boonCard.Add(row);

            boonCurtain.style.display = DisplayStyle.Flex;
            boonCurtain.Focus();
        }

        private void HandleCombatFeedbackPopup(Vector3 worldIso, int amount, bool isHeavy, bool isHeal)
        {
            if (combatPopups.Count == 0 || amount <= 0) return;
            if (IsAnyModalOpen || (atlas != null && atlas.IsOpen)) return;

            FloatingCombatPopup slot = combatPopups[combatPopupCursor % combatPopups.Count];
            combatPopupCursor = (combatPopupCursor + 1) % combatPopups.Count;
            slot.WorldIso = worldIso + new Vector3(((combatPopupCursor % 3) - 1) * 0.14f, 0.32f, 0f);
            slot.StartTime = Time.unscaledTime;
            slot.Duration = isHeavy ? 0.80f : 0.62f;
            slot.Active = true;

            slot.Label.text = isHeal ? ("+" + amount) : (isHeavy ? ("-" + amount + "!") : ("-" + amount));
            slot.Label.style.fontSize = isHeavy ? 18 : 14;
            slot.Label.style.color = isHeal
                ? new Color(0.42f, 1f, 0.62f)
                : isHeavy ? new Color(1f, 0.84f, 0.24f) : new Color(1f, 0.94f, 0.88f);
            slot.Label.style.display = DisplayStyle.Flex;

            if (isHeavy && !isHeal && rig != null)
                rig.AddShake(0.06f, 0.12f);
        }

        private void UpdateCombatPopups(float now)
        {
            if (combatPopupLayer == null || rig == null) return;
            bool hideAll = IsAnyModalOpen || (atlas != null && atlas.IsOpen) || IsCharacterFreeMapOnly;
            combatPopupLayer.style.display = hideAll ? DisplayStyle.None : DisplayStyle.Flex;
            if (hideAll) return;

            for (int i = 0; i < combatPopups.Count; i++)
            {
                FloatingCombatPopup p = combatPopups[i];
                if (!p.Active) continue;
                float elapsed = now - p.StartTime;
                if (elapsed < 0f || elapsed >= p.Duration)
                {
                    p.Active = false;
                    p.Label.style.display = DisplayStyle.None;
                    continue;
                }
                float t = Mathf.Clamp01(elapsed / p.Duration);
                Vector2 panelPt = rig.WorldToPanel(hud.Root, p.WorldIso);
                p.Label.style.left = panelPt.x - 16f;
                p.Label.style.top = panelPt.y - 26f - t * 34f;
                p.Label.style.opacity = 1f - t * t;
            }
        }

        private void RefreshProgressionHud(float now)
        {
            if (growthCard == null || world == null || !world.HasDirector || world.Director.Progression == null) return;
            KingdomProgressionSystem prog = world.Director.Progression;

            bool hideOverlay = IsAnyModalOpen || IsCharacterFreeMapOnly || (atlas != null && atlas.IsOpen);
            growthCard.style.display = hideOverlay ? DisplayStyle.None : DisplayStyle.Flex;

            if (!hideOverlay)
            {
                int step = prog.MilestoneStep;
                if (step != lastDisplayedMilestone || growthBody != null)
                {
                    lastDisplayedMilestone = step;
                    string title, hint, reward, tag;
                    prog.DescribeCurrentMilestone(out title, out hint, out reward, out tag);
                    var wave = world.Director.Tribulation;
                    if (tag == "wave")
                    {
                        string raidName = wave.Stage == 1 ? "첫 습격" : "다음 습격";
                        hint = wave.IsWaveActive
                            ? raidName + " 진행 중 · 본성을 방어하세요."
                            : raidName + "까지 " + System.Math.Ceiling(wave.CountdownSeconds) + "게임초 · 수비를 준비하세요.";
                    }
                    // The first raid shows its road early, whatever the current goal is.
                    if (wave.Stage == 1 && wave.HasApproach)
                        hint += "\n붉은 길로 적이 돌격합니다. 병사를 그 길에 [진지 방어]로 세워야 막을 수 있습니다.";
                    currentMilestoneActionTag = tag;
                    string progressTag = prog.AllMilestonesCompleted
                        ? "완수 (5/5)"
                        : ("(" + (step + 1) + "/" + KingdomProgressionSystem.TotalEarlyMilestones + ")");
                    growthTitleLbl.text = growthCollapsed ? ("목표 " + progressTag) : (title + " " + progressTag);
                    growthToggleBtn.text = growthCollapsed ? "펼치기" : "접기";
                    growthBody.style.display = growthCollapsed ? DisplayStyle.None : DisplayStyle.Flex;
                    growthCard.style.width = growthCollapsed ? 148 : 256;
                    growthHintLbl.text = hint;
                    growthRewardLbl.text = "보상: " + reward;
                    growthActionBtn.text = prog.AllMilestonesCompleted ? "승리 현황 보기" : "바로 실행";
                }
            }

            if (envoyAlertBtn != null)
            {
                bool showEnvoy = !hideOverlay && prog.HasPendingIncident;
                envoyAlertBtn.style.display = showEnvoy ? DisplayStyle.Flex : DisplayStyle.None;
                if (showEnvoy)
                {
                    float pulse = 0.85f + 0.15f * Mathf.Sin(now * 5.0f);
                    envoyAlertBtn.style.opacity = pulse;
                    envoyAlertBtn.text = "외교 사절: " + prog.ActiveIncident.LeaderName;
                }
            }

            if (boonAlertBtn != null)
            {
                bool showBoon = !hideOverlay && prog.HasPendingBoonOffer;
                boonAlertBtn.style.display = showBoon ? DisplayStyle.Flex : DisplayStyle.None;
                if (showBoon)
                {
                    float pulse = 0.85f + 0.15f * Mathf.Sin(now * 5.6f);
                    boonAlertBtn.style.opacity = pulse;
                }
            }
        }
    }
}
