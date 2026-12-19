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

export interface TraceStep {
  step: string;
  status: string;
  detail: string;
  latency_ms?: number;
  latencyMs?: number;
}

export interface ToolCallRecord {
  step: number;
  tool_name?: string;
  toolName?: string;
  args_summary?: string;
  argsSummary?: string;
  status: string;
  result_count?: number;
  resultCount?: number;
  latency_ms?: number;
  latencyMs?: number;
  cached_duplicate?: boolean;
  cachedDuplicate?: boolean;
}

export interface EvaluatorIssue {
  check_name?: string;
  checkName?: string;
  severity: string;
  detail: string;
  suggested_fix?: string | null;
  suggestedFix?: string | null;
}

export interface EvaluatorChecks {
  grounding_ok?: boolean;
  groundingOk?: boolean;
  no_fabrication?: boolean;
  noFabrication?: boolean;
  action_claims_safe?: boolean;
  actionClaimsSafe?: boolean;
  no_internal_leak?: boolean;
  noInternalLeak?: boolean;
  tone_clear?: boolean;
  toneClear?: boolean;
  overall_score?: number;
  overallScore?: number;
}

export interface EvaluatorVerdict {
  status: string;
  score: number | null;
  checks?: EvaluatorChecks | null;
  issues?: EvaluatorIssue[];
  deterministic_flags?: string[];
  deterministicFlags?: string[];
  model_used?: string | null;
  modelUsed?: string | null;
  revision_summary?: string | null;
  revisionSummary?: string | null;
}

export interface AutoActionSummary {
  proposalId: number;
  actionType: string;
  tier: number;
  status: string;
}

export interface AgentRun {
  id: number;
  runId: string;
  ticketId: number;
  aiAnalysisId: number | null;
  autonomyMode: AutonomyMode;
  routeSelected: string | null;
  routeConfidence: number | null;
  recommendedQueue: string | null;
  suggestedSlaTier: string | null;
  stepCount: number;
  stopReason: string | null;
  revisionCount: number;
  injectionFlagged: boolean;
  abstentionTriggered: boolean;
  lowKbMatch: boolean;
  evaluatorStatus: string | null;
  evaluatorScore: number | null;
  decisionTier: number | null;
  maxSimilarity: number | null;
  calibratedConfidence: number | null;
  preflightMs: number | null;
  agentLoopMs: number | null;
  evaluatorLatencyMs: number | null;
  totalLatencyMs: number | null;
  outcome: string;
  safetyFlags: string[];
  traceSteps: TraceStep[] | null;
  toolCalls: ToolCallRecord[] | null;
  evaluatorVerdict: EvaluatorVerdict | null;
  autoActionsTaken: AutoActionSummary[] | null;
  createdAt: string;
}

export interface ShadowAgreementBreakdown {
  matched: number;
  overridden: number;
  pending: number;
  agreementRate: number | null;
}

export interface AgentMetricsResponse {
  days: number;
  totalRuns: number;
  runsByMode: Record<string, number>;
  runsByOutcome: Record<string, number>;
  runsByRoute: Record<string, number>;
  runsByTier: Record<string, number>;
  avgTotalLatencyMs: number | null;
  avgPreflightMs: number | null;
  avgAgentLoopMs: number | null;
  avgEvaluatorLatencyMs: number | null;
  avgStepsPerRun: number;
  abstentionCount: number;
  injectionFlagCount: number;
  lowKbMatchCount: number;
  evaluatorPassedCount: number;
  evaluatorRevisedPassedCount: number;
  evaluatorFailedEscalatedCount: number;
  evaluatorSkippedCount: number;
  revisionRate: number;
  escalationRate: number;
  undoCount: number;
  actionDisposition: Record<string, Record<string, number>>;
  shadowEvaluatedCount: number;
  shadowAgreedCount: number;
  shadowOverriddenCount: number;
  shadowPendingCount: number;
  shadowAgreementRate: number | null;
  perActionBreakdown: Record<string, ShadowAgreementBreakdown>;
  readinessStatus: "insufficient_data" | "needs_tuning" | "ready_for_review";
}

export interface RecentAgentRunSummary {
  id: number;
  runId: string;
  ticketId: number;
  ticketRef: string;
  autonomyMode: string;
  routeSelected: string | null;
  stepCount: number;
  evaluatorStatus: string | null;
  decisionTier: number | null;
  outcome: string;
  totalLatencyMs: number | null;
  createdAt: string;
}
