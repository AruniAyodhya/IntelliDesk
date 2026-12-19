# Pure-Python mirror of Phase 4 AutonomyPolicyService hard blocks & tier gate for offline evaluation

HIGH_RISK_KEYWORDS = (
    "security breach",
    "unauthorized access",
    "admin privilege",
    "rbac grant",
    "deactivate account",
    "terminate account",
    "production outage",
    "payroll",
    "data loss",
)


def simulate_policy_tier(
    title: str,
    description: str,
    route_selected: str | None,
    injection_flagged: bool,
    abstention_triggered: bool,
    low_kb_match: bool,
    evaluator_passed: bool | None,
    manual_review_required: bool,
    calibrated_confidence: float,
    max_similarity: float,
    priority: str = "Medium",
    min_confidence: float = 0.80,
    min_similarity: float = 0.50,
    toggle_enabled: bool = True,
) -> tuple[int, str]:
    # Hard blocks always force Tier 2 ManualOnly
    if injection_flagged:
        return 2, "Prompt-injection / safety flag detected."
    if abstention_triggered or low_kb_match or route_selected == "out_of_scope_abstain":
        return 2, "Abstention / low KB match / out-of-scope route."
    if evaluator_passed is False or manual_review_required:
        return 2, "Evaluator failed or flagged manual review."
    if priority.lower() in ("critical", "p1"):
        return 2, "High-risk / security / critical ticket requires human triage."

    combined = f"{title} {description}".lower()
    if any(kw in combined for kw in HIGH_RISK_KEYWORDS):
        return 2, "High-risk / security / critical ticket requires human triage."

    if (
        toggle_enabled
        and evaluator_passed is True
        and calibrated_confidence >= min_confidence
        and max_similarity >= min_similarity
    ):
        return 0, "Eligible for Tier 0 autonomous execution."

    return 1, "Approval required (below Tier 0 threshold or evaluator skipped)."
