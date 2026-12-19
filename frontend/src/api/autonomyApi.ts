import apiClient from "./apiClient";
import type {
  AgentActionProposal,
  AgentMetricsResponse,
  AgentRun,
  AgentSettings,
  RecentAgentRunSummary,
  TicketAgentActionsResponse,
} from "../types/autonomy";

export async function getAutonomySettings(): Promise<AgentSettings> {
  const { data } = await apiClient.get<AgentSettings>("/admin/autonomy-settings");
  return data;
}

export async function updateAutonomySettings(
  payload: Omit<AgentSettings, "id" | "updatedByUserId" | "updatedAt">
): Promise<AgentSettings> {
  const { data } = await apiClient.put<AgentSettings>("/admin/autonomy-settings", payload);
  return data;
}

export async function getTicketAgentActions(
  ticketId: number
): Promise<TicketAgentActionsResponse> {
  const { data } = await apiClient.get<TicketAgentActionsResponse>(
    `/tickets/${ticketId}/agent-actions`
  );
  return data;
}

export async function approveAgentProposal(
  ticketId: number,
  proposalId: number,
  editedMessage?: string
): Promise<AgentActionProposal> {
  const { data } = await apiClient.post<AgentActionProposal>(
    `/tickets/${ticketId}/agent-actions/${proposalId}/approve`,
    editedMessage ? { editedMessage } : {}
  );
  return data;
}

export async function rejectAgentProposal(
  ticketId: number,
  proposalId: number,
  reason?: string
): Promise<AgentActionProposal> {
  const { data } = await apiClient.post<AgentActionProposal>(
    `/tickets/${ticketId}/agent-actions/${proposalId}/reject`,
    reason ? { reason } : {}
  );
  return data;
}

export async function undoAgentProposal(
  ticketId: number,
  proposalId: number
): Promise<AgentActionProposal> {
  const { data } = await apiClient.post<AgentActionProposal>(
    `/tickets/${ticketId}/agent-actions/${proposalId}/undo`
  );
  return data;
}

export async function getTicketAgentRuns(ticketId: number): Promise<AgentRun[]> {
  const { data } = await apiClient.get<{ runs: AgentRun[] }>(`/tickets/${ticketId}/agent-runs`);
  return data.runs ?? [];
}

export async function getAgentMetrics(days: number): Promise<AgentMetricsResponse> {
  const { data } = await apiClient.get<AgentMetricsResponse>("/admin/agent-metrics", {
    params: { days },
  });
  return data;
}

export async function getRecentAgentRuns(params: {
  days?: number;
  limit?: number;
  route?: string;
  outcome?: string;
  tier?: number;
}): Promise<RecentAgentRunSummary[]> {
  const { data } = await apiClient.get<{ items: RecentAgentRunSummary[] }>("/admin/agent-runs", {
    params,
  });
  return data.items ?? [];
}
