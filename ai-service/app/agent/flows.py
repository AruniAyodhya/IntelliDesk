from dataclasses import dataclass

from app.schemas import CategoryLiteral, DepartmentLiteral, RouteName


@dataclass(frozen=True)
class RouteConfig:
    name: RouteName
    recommended_queue: DepartmentLiteral
    suggested_sla_tier: str
    default_category: CategoryLiteral
    rubric_bullets: tuple[str, ...]
    system_prompt_addon: str


ROUTE_CONFIGS: dict[RouteName, RouteConfig] = {
    "network_vpn_flow": RouteConfig(
        name="network_vpn_flow",
        recommended_queue="Network & Infrastructure",
        suggested_sla_tier="P2 - 4h",
        default_category="Network & VPN",
        rubric_bullets=(
            "Verify baseline internet connectivity and hotspot/Wi-Fi isolation.",
            "Check VPN client authentication, MFA push timing, and error codes.",
            "Confirm virtual IP assignment, DNS resolution, and local cache flush.",
            "Collect timestamps and client logs before escalating to Network & Infrastructure.",
        ),
        system_prompt_addon=(
            "Focus the checklist on network connectivity, VPN/MFA authentication, "
            "virtual IP/DNS checks, and escalation log collection."
        ),
    ),
    "access_identity_flow": RouteConfig(
        name="access_identity_flow",
        recommended_queue="IT Service Desk",
        suggested_sla_tier="P2 - 4h",
        default_category="Password & Access",
        rubric_bullets=(
            "Verify requester identity and approval status before any access action.",
            "Check account lockout, password expiry, and MFA device registration policy.",
            "Confirm required security group or RBAC role entitlement.",
            "Never claim a password reset or permission grant has already been completed.",
        ),
        system_prompt_addon=(
            "Focus on identity verification, policy checks, group/role assignment, "
            "and strict security boundaries. Never claim a reset was performed."
        ),
    ),
    "hardware_flow": RouteConfig(
        name="hardware_flow",
        recommended_queue="IT Service Desk",
        suggested_sla_tier="P3 - 8h",
        default_category="Hardware & Laptops",
        rubric_bullets=(
            "Check physical connections, power indicators, cables, and docking state.",
            "Isolate driver, port, spooler, or peripheral calibration issues.",
            "Verify device asset details, physical damage, and warranty status if applicable.",
            "Prepare deskside support or replacement handoff if hardware fault persists.",
        ),
        system_prompt_addon=(
            "Focus on physical/power checks, driver or port isolation, "
            "asset/warranty verification, and deskside handoff criteria."
        ),
    ),
    "software_app_flow": RouteConfig(
        name="software_app_flow",
        recommended_queue="Business Applications",
        suggested_sla_tier="P3 - 8h",
        default_category="Business Systems",
        rubric_bullets=(
            "Capture application version, exact error message, and affected module.",
            "Check client cache, session state, profile sync, and add-in interference.",
            "Verify license entitlement, mailbox quota, or backend service status.",
            "Escalate persistent timeouts or data issues to Business Applications / L2.",
        ),
        system_prompt_addon=(
            "Focus on application version/cache/logs, license entitlement, "
            "service status checks, and clear L2 or vendor escalation criteria."
        ),
    ),
    "out_of_scope_abstain": RouteConfig(
        name="out_of_scope_abstain",
        recommended_queue="IT Service Desk",
        suggested_sla_tier="Manual Triage",
        default_category="Business Systems",
        rubric_bullets=(
            "No matching IT KB procedure applies; perform manual triage.",
            "Redirect non-IT requests (HR, payroll, facilities) to the appropriate department.",
        ),
        system_prompt_addon=(
            "Abstain from troubleshooting generation and direct manual triage or department handoff."
        ),
    ),
}

CATEGORY_TO_ROUTE: dict[str, RouteName] = {
    "Network & VPN": "network_vpn_flow",
    "Password & Access": "access_identity_flow",
    "Hardware & Laptops": "hardware_flow",
    "Printers & Peripherals": "hardware_flow",
    "Email & Outlook": "software_app_flow",
    "Business Systems": "software_app_flow",
}


def get_route_config(route_name: RouteName) -> RouteConfig:
    return ROUTE_CONFIGS[route_name]
