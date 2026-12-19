export type AutonomyMode = "Off" | "Shadow" | "Assisted" | "AutoTriage";

export interface AgentSettings {
  id: number;
  mode: AutonomyMode;
  minAutoExecuteConfidence: number;
  minAutoExecuteSimilarity: number;
  enableAutoCategoryPriority: boolean;
  enableAutoAssign: boolean;
  enableDuplicateLink: boolean;
  enableAutoAckReply: boolean;
  updatedByUserId: number | null;
  updatedAt: string;
}

export type ProposalStatus =
  | "Proposed"
  | "ShadowLogged"
  | "AutoExecuted"
  | "Approved"
  | "Rejected"
  | "Undone"
  | "ManualOnly"
  | "Failed";

export interface AgentActionProposal {
  id: number;
  ticketId: number;
  runId: string;
  idempotencyKey: string;
  actionType: string;
  tier: number;
  status: ProposalStatus;
  payloadJson: string;
  previousStateJson: string | null;
  reason: string;
  calibratedConfidence: number | null;
  maxSimilarity: number | null;
  createdAt: string;
  decidedAt: string | null;
  decidedByUserId: number | null;
  actorLabel: string | null;
  canApprove: boolean;
  canReject: boolean;
  canUndo: boolean;
}

export interface TicketAgentActionsResponse {
  currentMode: AutonomyMode;
  ticketHighestTier: number;
  latestRunId: string | null;
  proposals: AgentActionProposal[];
}
