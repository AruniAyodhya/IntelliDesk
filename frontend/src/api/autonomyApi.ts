import apiClient from "./apiClient";
import type {
  AgentActionProposal,
  AgentSettings,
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
