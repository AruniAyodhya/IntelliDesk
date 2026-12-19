export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface CategoryOption {
  categoryId: number;
  name: string;
  defaultDepartmentId: number;
}

export interface SupportAgentOption {
  userId: number;
  fullName: string;
  email: string;
  roleName: string;
}

export interface TicketSummary {
  ticketId: number;
  ticketRef: string;
  title: string;
  status: string;
  priority: string;
  impact: string;
  categoryId: number;
  categoryName: string;
  requesterId: number;
  requesterName: string;
  assignedTo: number | null;
  assigneeName: string | null;
  createdAt: string;
  updatedAt: string;
  resolvedAt: string | null;
  closedAt?: string | null;
}

export interface TicketComment {
  commentId: number;
  authorId: number;
  authorName: string;
  body: string;
  isInternal: boolean;
  createdAt: string;
}

export interface AttachmentItem {
  attachmentId: number;
  fileName: string;
  storageKey: string;
  mimeType: string;
  sizeBytes: number;
  uploadedBy: number;
  uploaderName: string;
  createdAt: string;
}

export interface TicketHistoryItem {
  historyId: number;
  changedBy: number;
  changedByName: string;
  fieldName: string;
  oldValue: string | null;
  newValue: string | null;
  changedAt: string;
}

export interface AiAnalysisSourceItem {
  articleId: number;
  articleTitle: string;
  retrievalRank: number;
  similarityScore: number;
}

export interface CitedArticleItem {
  kbId: string;
  articleId: number;
  title: string;
  section: string;
  excerpt: string;
}

export interface AiAnalysisSummary {
  analysisId: number;
  modelVersion: string;
  predictedCategoryId: number | null;
  predictedCategoryName: string | null;
  predictedPriority: string | null;
  recommendedDepartmentId: number | null;
  recommendedDepartmentName: string | null;
  confidence: number;
  rationale: string | null;
  suggestedDraft: string | null;
  analystTroubleshootingSteps: string | null;
  requesterReplyDraft: string | null;
  maxSimilarity?: number | null;
  abstentionTriggered?: boolean;
  lowKbMatch?: boolean;
  strippedCitations?: string[];
  citedArticles?: CitedArticleItem[];
  reviewStatus: string;
  reviewedBy: number | null;
  reviewedAt: string | null;
  createdAt: string;
  sources: AiAnalysisSourceItem[];
}

export interface TicketDetail extends TicketSummary {
  description: string;
  comments: TicketComment[];
  attachments: AttachmentItem[];
  history: TicketHistoryItem[];
  latestAiAnalysis: AiAnalysisSummary | null;
}

export interface KnowledgeArticleItem {
  articleId: number;
  title: string;
  body: string;
  categoryId: number;
  categoryName: string;
  status: string;
  authorId: number;
  authorName: string;
  reviewedAt: string | null;
  publishedAt: string | null;
}
