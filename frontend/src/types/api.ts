export type MoodType = 'blueprint' | 'warm' | 'night';
export type LayoutType = 'corridor' | 'circle' | 'gallery';
export type ExhibitType = 'text' | 'image' | 'timeline' | 'floating';

export interface UserDto {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
  dailyQuota: number;
  usedToday: number;
  isActive: boolean;
}

export interface LocalAssetDescriptor {
  id: string;
  label: string;
  imageUrl: string;
  prefabKind: string;
  license: string;
  author: string;
}

export interface MuseumSummaryDto {
  id: string;
  topic: string;
  title: string;
  summary: string;
  targetRoomCount: number;
  generatedRoomCount: number;
  status: string;
  visibility: string;
  shareToken: string | null;
  modelUsed: string;
  promptVersion: string;
  schemaVersion: string;
  isDemoSample: boolean;
  lastErrorCode: string | null;
  lastErrorMessage: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface ExhibitDto {
  id: string;
  orderIndex: number;
  type: ExhibitType;
  title: string;
  text: string;
  assetId: string | null;
}

export interface RoomDto {
  id: string;
  orderIndex: number;
  title: string;
  mood: MoodType;
  layout: LayoutType;
  narration: string;
  exhibits: ExhibitDto[];
}

export interface MuseumDetailDto {
  id: string;
  ownerId: string;
  ownerDisplayName: string;
  topic: string;
  title: string;
  summary: string;
  targetRoomCount: number;
  status: string;
  visibility: string;
  shareToken: string | null;
  modelUsed: string;
  promptVersion: string;
  schemaVersion: string;
  isDemoSample: boolean;
  lastErrorCode: string | null;
  lastErrorMessage: string | null;
  aiDisclaimer: string;
  createdAt: string;
  updatedAt: string;
  rooms: RoomDto[];
}

export interface GuideMessageDto {
  id: string;
  exhibitId: string;
  question: string;
  answer: string;
  modelUsed: string;
  promptVersion: string;
  aiDisclaimer: string;
  createdAt: string;
}

export interface ShareLinkResponse {
  shareToken: string;
  sharePath: string;
  visibility: string;
}

export interface GenerationRunDto {
  id: string;
  museumId: string;
  museumTitle: string;
  model: string;
  fallbackUsed: boolean;
  promptVersion: string;
  schemaVersion: string;
  roomsAttempted: number;
  roomsValidFirstTry: number;
  roomsValidAfterRetry: number;
  retryCount: number;
  durationMs: number;
  firstRoomLatencyMs: number | null;
  status: string;
  errorCode: string | null;
  startedAt: string;
  completedAt: string | null;
}

export interface AdminAuditLogDto {
  id: string;
  adminEmail: string;
  action: string;
  target: string;
  details: string;
  createdAt: string;
}

export interface AiStatusDto {
  providerMode: string;
  liveApiConfigured: boolean;
  activeModel: string;
  fallbackModel: string;
  activePromptVersion: string;
  schemaVersion: string;
  previousModel: string | null;
  previousPromptVersion: string | null;
  availableModels: string[];
  availablePromptVersions: string[];
  totalRuns: number;
  firstTryValidRatePct: number;
  afterRetryValidRatePct: number;
  medianFirstRoomLatencyMs: number | null;
  helpfulFeedbackCount: number;
  unhelpfulFeedbackCount: number;
  helpfulRatePct: number | null;
  openFeedbackCount: number;
  recentRuns: GenerationRunDto[];
  recentAuditLogs: AdminAuditLogDto[];
}

export interface AdminUserDto {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
  isActive: boolean;
  dailyQuota: number;
  museumCount: number;
  usedToday: number;
  createdAt: string;
}

export interface FeedbackDto {
  id: string;
  museumId: string;
  museumTitle: string;
  exhibitId: string | null;
  exhibitTitle: string | null;
  userEmail: string;
  isHelpful: boolean;
  reason: string | null;
  comment: string | null;
  status: string;
  createdAt: string;
}

export interface HealthDto {
  status: string;
  providerMode: string;
  liveApiConfigured: boolean;
  model: string;
}
