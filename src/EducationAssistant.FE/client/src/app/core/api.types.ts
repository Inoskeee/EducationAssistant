// API contracts for EducationAssistant.InternalApi

// Note: depending on ASP.NET JSON configuration, enum values can be sent as either
// strings ("Student") or numbers (0/1/2...). We accept both.
export type UserRole = 'Student' | 'Teacher' | 'Administrator' | number;

export interface UserDto {
  id: number;
  email: string;
  name: string;
  surname: string;
  patronymic: string;
  role: UserRole;
  streamId?: number | null;
  streamCode?: string | null;
  studentGroupId?: number | null;
  studentGroupCode?: string | null;
}

export interface StreamDto {
  id: number;
  code: string;
  isActive: boolean;
}

export interface StudentGroupDto {
  id: number;
  code: string;
  streamId: number;
  isActive: boolean;
}

export interface StreamWithGroupsDto {
  id: number;
  code: string;
  isActive: boolean;
  groups: StudentGroupDto[];
}

export interface CreateStreamRequest {
  code: string;
}

export interface CreateStreamResponse {
  ok: boolean;
  reason?: string | null;
  stream?: StreamDto | null;
}

export interface CreateGroupRequest {
  streamId: number;
  code: string;
}

export interface CreateGroupResponse {
  ok: boolean;
  reason?: string | null;
  group?: StudentGroupDto | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  ok: boolean;
  reason?: string | null;
  token?: string | null;
  user?: UserDto | null;
}

export interface AnalyzeLabResponse {
  ok: boolean;
  queued: boolean;
  error?: string | null;
  submissionId?: number | null;
}

export interface LabWorkDto {
  id: number;
  number: number;
  title: string;
  description?: string | null;
  isActive: boolean;
  deadlineUtc?: string | null;
  defaultMaxAttempts: number;
  hasAssignmentFile: boolean;
  // Populated for students only
  attemptsUsed?: number | null;
  attemptsAllowed?: number | null;
  remainingAttempts?: number | null;
  canSubmit: boolean;
  // Component configuration
  codeEnabled: boolean;
  reportEnabled: boolean;
  // Per-component attempt counters (student only)
  codeAttemptsUsed: number;
  reportAttemptsUsed: number;
}

export interface TeacherLabWorkDto {
  id: number;
  number: number;
  title: string;
  description?: string | null;
  isActive: boolean;
  deadlineUtc?: string | null;
  defaultMaxAttempts: number;
  hasAssignmentFile: boolean;
  assignedStreams: { streamId: number; streamCode: string }[];
  evaluationPrompt?: string | null;
  codeEnabled: boolean;
  reportEnabled: boolean;
}

export interface CreateLabResponse {
  ok: boolean;
  reason?: string | null;
  labId?: number | null;
}

export type ReviewStatus = 'ok' | 'has_remarks' | 'needs_attention' | 'critical' | 'unknown';

export interface LabSubmissionResultDto {
  schemaVersion: string;
  documentTitle?: string | null;
  analyzedAtUtc?: string | null;
  resultJson: string;
  issuesTotal?: number | null;
  issuesHigh?: number | null;
  issuesMedium?: number | null;
  issuesLow?: number | null;
  recommendationsTotal?: number | null;
  criteriaMet?: number | null;
  criteriaPartial?: number | null;
  criteriaMissing?: number | null;
  criteriaUnknown?: number | null;
  reviewStatus?: ReviewStatus | null;
}

// ── Analytics (component-aware, no scores) ─────────────────────────────────

export type ComponentName = 'Code' | 'Report';

export type SubmissionState = 'not_started' | 'processing' | 'failed' | 'completed';

export type LabCompletionStatus =
  | 'not_started'
  | 'in_progress'
  | 'completed'
  | 'needs_attention'
  | 'critical';

export type TrendLabel = 'improving' | 'stable' | 'worsening' | 'not_enough_data';

export interface AnalyticsIssuesDto {
  high: number;
  medium: number;
  low: number;
  total: number;
}

export interface AnalyticsCriteriaDto {
  met: number;
  partial: number;
  missing: number;
  unknown: number;
}

export interface AnalyticsAverageIssuesDto {
  high: number;
  medium: number;
  low: number;
  total: number;
}

export interface AnalyticsAverageCriteriaDto {
  met: number;
  partial: number;
  missing: number;
  unknown: number;
}

export interface StudentComponentAnalyticsDto {
  component: ComponentName;
  enabled: boolean;
  submissionState: SubmissionState;
  attemptsUsed: number;
  attemptsAllowed: number;
  remainingAttempts: number;
  bestSubmissionId?: number | null;
  latestSubmissionId?: number | null;
  lastSubmittedAtUtc?: string | null;
  reviewStatus?: ReviewStatus | null;
  issues: AnalyticsIssuesDto;
  criteria: AnalyticsCriteriaDto;
  recommendationsTotal: number;
}

export interface StudentLabAnalyticsDto {
  labId: number;
  labNumber: number;
  labTitle: string;
  deadlineUtc?: string | null;
  labCompletionStatus: LabCompletionStatus;
  components: StudentComponentAnalyticsDto[];
}

export interface StudentAnalyticsSummaryDto {
  assignedLabs: number;
  labsStarted: number;
  labsCompleted: number;
  componentsCompleted: number;
  componentsWithCriticalStatus: number;
  componentsNeedingAttention: number;
  totalHighIssues: number;
  totalMissingCriteria: number;
  totalRecommendations: number;
  trendLabel: TrendLabel;
}

export interface StudentPriorityActionDto {
  labNumber: number;
  labTitle: string;
  component: string;
  text: string;
}

export interface StudentCriterionIssueDto {
  labNumber: number;
  labTitle: string;
  component: string;
  criterionId: string;
  title: string;
  status: 'missing' | 'partial' | 'unknown' | string;
  required: boolean;
  notes?: string | null;
}

export interface StudentAnalyticsInsightsDto {
  priorityActions: StudentPriorityActionDto[];
  problemCriteria: StudentCriterionIssueDto[];
}

// ── Topic weakness ─────────────────────────────────────────────────────────

export interface TopicWeaknessDto {
  topicKey: string;
  topicLabel: string;
  weaknessScore: number;
  highCount: number;
  mediumCount: number;
  lowCount: number;
  recurrence: number;
  affectedLabNumbers: number[];
  trendLabel: 'persistent' | 'improving' | 'new';
  explainability: string;
}

export interface TopicRecommendationDto {
  topicKey: string;
  topicLabel: string;
  actions: string[];
  successCriteria: string;
}

export interface GroupTopicWeaknessDto {
  topicKey: string;
  topicLabel: string;
  groupImpactScore: number;
  shareOfStudentsAffected: number;
  averageSeverityScore: number;
  trendLabel: 'persistent' | 'partial' | 'improving';
  affectedStudentIds: number[];
  explainability: string;
}

export interface ReteachRecommendationDto {
  topicKey: string;
  topicLabel: string;
  priority: 'high' | 'medium' | 'low';
  why: string;
  studentsAtRiskIds: number[];
}

export interface StudentAnalyticsDto {
  summary: StudentAnalyticsSummaryDto;
  labs: StudentLabAnalyticsDto[];
  insights: StudentAnalyticsInsightsDto;
  weakTopics: TopicWeaknessDto[];
  recommendations: TopicRecommendationDto[];
}

// ── Teacher Analytics ───────────────────────────────────────────────────────

export interface TeacherGroupDto {
  groupId: number;
  groupCode: string;
  streamId: number;
  streamCode: string;
  studentsCount: number;
}

export interface TeacherStudentListItemDto {
  studentId: number;
  fullName: string;
  email: string;
}

export interface TeacherGroupContextDto {
  groupId: number;
  groupCode: string;
  streamId: number;
  streamCode: string;
}

export interface TeacherGroupSummaryDto {
  studentsCount: number;
  activeStudentsCount: number;
  assignedLabsCount: number;
  labsCovered: number;
  componentsCompleted: number;
  studentsWithCriticalStatus: number;
  studentsNeedingAttention: number;
  totalHighIssues: number;
  totalMissingCriteria: number;
  completionRate: number;
  trendLabel: TrendLabel;
}

export interface TeacherGroupComponentAnalyticsDto {
  component: ComponentName;
  enabled: boolean;
  submittedCount: number;
  completedCount: number;
  processingCount: number;
  failedCount: number;
  criticalCount: number;
  needsAttentionCount: number;
  completionRate: number;
}

export interface TeacherGroupLabAnalyticsDto {
  labId: number;
  labNumber: number;
  labTitle: string;
  deadlineUtc?: string | null;
  studentsStarted: number;
  studentsCompletedAllEnabledComponents: number;
  completionRate: number;
  components: TeacherGroupComponentAnalyticsDto[];
  averageIssues: AnalyticsAverageIssuesDto;
  averageCriteria: AnalyticsAverageCriteriaDto;
}

export type RiskLevel = 'none' | 'high' | 'medium' | 'low' | 'ok';

export interface TeacherGroupStudentRowDto {
  studentId: number;
  fullName: string;
  labsStarted: number;
  labsCompleted: number;
  componentsCompleted: number;
  highIssuesTotal: number;
  missingCriteriaTotal: number;
  attemptsTotal: number;
  lastActivityUtc?: string | null;
  trendLabel: TrendLabel;
  riskLevel: RiskLevel;
}

export interface TeacherGroupTopMissingCriterionDto {
  criterionId: string;
  title: string;
  component: string;
  missingCount: number;
  partialCount: number;
  affectedStudentsCount: number;
}

export interface TeacherGroupSuspiciousSummaryDto {
  studentId: number;
  fullName: string;
  fragmentsTotal: number;
  fragmentsHigh: number;
  fragmentsMedium: number;
}

export interface TeacherGroupInsightsDto {
  topMissingCriteria: TeacherGroupTopMissingCriterionDto[];
  suspiciousFragmentsTopStudents: TeacherGroupSuspiciousSummaryDto[];
  studentsWithSuspiciousFragments: number;
  suspiciousFragmentsHigh: number;
  suspiciousFragmentsMedium: number;
}

export type DeadlineSubmissionStatus =
  | 'completed_on_time'
  | 'completed_late'
  | 'partially_completed_on_time'
  | 'partially_completed_late'
  | 'overdue_not_completed'
  | 'not_due_yet_not_completed'
  | 'no_deadline';

export interface TeacherGroupLabFilterDto {
  labId: number;
  labNumber: number;
  labTitle: string;
  deadlineUtc?: string | null;
}

export interface TeacherLabDeadlineSummaryDto {
  totalStudents: number;
  submittedCount: number;
  partiallySubmittedCount: number;
  notSubmittedCount: number;
  submittedOnTimeCount: number;
  submittedLateCount: number;
  overdueNotSubmittedCount: number;
  notDueYetNotSubmittedCount: number;
  submissionRate: number;
  onTimeRate: number;
  lateRate: number;
  averageDelayDays?: number | null;
  averageDelayWeeks?: number | null;
  averageAttemptCount: number;
}

export interface TeacherLabStudentDeadlineRowDto {
  studentId: number;
  fullName: string;
  submissionStatus: DeadlineSubmissionStatus;
  deadlineUtc?: string | null;
  lastSubmittedAtUtc?: string | null;
  attemptCount: number;
  delayDays: number;
  delayWeeks: number;
  codeEnabled: boolean;
  reportEnabled: boolean;
  codeStatus?: SubmissionState | null;
  reportStatus?: SubmissionState | null;
}

export interface TeacherStudentLabDeadlineDto {
  studentId: number;
  fullName: string;
  labId: number;
  labNumber: number;
  labTitle: string;
  deadlineUtc?: string | null;
  submissionStatus: DeadlineSubmissionStatus;
  attemptCount: number;
  lastSubmittedAtUtc?: string | null;
  delayDays: number;
  delayWeeks: number;
  codeEnabled: boolean;
  reportEnabled: boolean;
  codeStatus?: SubmissionState | null;
  reportStatus?: SubmissionState | null;
  bestSubmissionId?: number | null;
}

export interface TeacherGroupAnalyticsDto {
  group: TeacherGroupContextDto;
  summary: TeacherGroupSummaryDto;
  labs: TeacherGroupLabAnalyticsDto[];
  students: TeacherGroupStudentRowDto[];
  insights: TeacherGroupInsightsDto;
  selectedLab?: TeacherGroupLabFilterDto | null;
  deadlineSummary?: TeacherLabDeadlineSummaryDto | null;
  deadlineStudents?: TeacherLabStudentDeadlineRowDto[] | null;
  groupWeakTopics?: GroupTopicWeaknessDto[] | null;
  reteachRecommendations?: ReteachRecommendationDto[] | null;
}

export interface TeacherStudentContextDto {
  studentId: number;
  fullName: string;
  groupId: number;
  groupCode: string;
}

export interface TeacherStudentSummaryDto {
  labsStarted: number;
  labsCompleted: number;
  componentsCompleted: number;
  highIssuesTotal: number;
  missingCriteriaTotal: number;
  attemptsTotal: number;
  trendLabel: TrendLabel;
  riskLevel: RiskLevel;
}

export interface ComparisonItemDto {
  student: number;
  groupAverage: number;
  delta: number;
}

export interface TeacherStudentComparisonDto {
  completionRate: ComparisonItemDto;
  highIssuesPerCompletedComponent: ComparisonItemDto;
  mediumIssuesPerCompletedComponent: ComparisonItemDto;
  missingCriteriaPerCompletedComponent: ComparisonItemDto;
  partialCriteriaPerCompletedComponent: ComparisonItemDto;
  attemptsPerStartedComponent: ComparisonItemDto;
  onTimeSubmissionRate: ComparisonItemDto;
}

export interface TeacherStudentSuspiciousFragmentDto {
  submissionId: number;
  labNumber: number;
  labTitle: string;
  component: string;
  confidenceLevel: 'low' | 'medium' | 'high' | string;
  category: string;
  reason: string;
  excerpt: string;
  teacherQuestions: string[];
}

export interface TeacherStudentInsightsDto {
  priorityActions: StudentPriorityActionDto[];
  problemCriteria: StudentCriterionIssueDto[];
  suspiciousFragments: TeacherStudentSuspiciousFragmentDto[];
}

export interface TeacherStudentAnalyticsDto {
  student: TeacherStudentContextDto;
  summary: TeacherStudentSummaryDto;
  comparison: TeacherStudentComparisonDto;
  labs: StudentLabAnalyticsDto[];
  insights: TeacherStudentInsightsDto;
  selectedLab?: TeacherGroupLabFilterDto | null;
  selectedLabSubmission?: TeacherStudentLabDeadlineDto | null;
  weakTopics?: TopicWeaknessDto[] | null;
  recommendations?: TopicRecommendationDto[] | null;
}

export interface SuspiciousFragmentsResponseDto {
  detectionReason?: string | null;
  fragments: SuspiciousFragmentDto[];
}

export type SuspiciousFragmentType = 'code' | 'report';
export type SuspiciousFragmentCategory =
  | 'style_shift'
  | 'naming_anomaly'
  | 'complexity_spike'
  | 'semantic_mismatch'
  | 'llm_pattern'
  | 'consistency'
  | 'structure_mismatch'
  | 'semantic_inconsistency'
  | 'generation_artifacts'
  | string;

export type SuspiciousConfidenceLevel = 'low' | 'medium' | 'high';

export interface SuspiciousFragmentDto {
  id: number;
  fragmentType: SuspiciousFragmentType;
  category: SuspiciousFragmentCategory;
  confidenceLevel: SuspiciousConfidenceLevel;
  signals?: string[] | null;
  reason: string;
  excerpt: string;
  filePath?: string | null;
  functionName?: string | null;
  lineStart?: number | null;
  lineEnd?: number | null;
  section?: string | null;
  page?: number | null;
  teacherQuestions?: string[] | null;
  detectorModel?: string | null;
  detectorSchemaVersion?: string | null;
  detectedAtUtc: string;
}

// ── Component Submissions ───────────────────────────────────────────────────

export type LabComponentType = 'Code' | 'Report';

export interface ComponentSubmissionDto {
  id: number;
  component: string;
  attemptNumber: number;
  originalFileName: string;
  fileSizeBytes: number;
  status: 'Processing' | 'Completed' | 'Failed';
  createdAtUtc: string;
  completedAtUtc?: string | null;
  reviewStatus?: ReviewStatus | null;
  issuesHigh?: number | null;
  issuesMedium?: number | null;
  issuesLow?: number | null;
  recommendationsTotal?: number | null;
}

export interface ComponentSubmissionDetailDto {
  id: number;
  laboratoryWorkId: number;
  component: string;
  attemptNumber: number;
  originalFileName: string;
  fileSizeBytes: number;
  status: 'Processing' | 'Completed' | 'Failed';
  errorMessage?: string | null;
  createdAtUtc: string;
  completedAtUtc?: string | null;
  result?: LabSubmissionResultDto | null;
}

// ── Editable lab rubric (task18) ────────────────────────────────────────────

export type RubricComponent = 'code' | 'report' | 'both';
export type RubricSeverity = 'low' | 'medium' | 'high';
export type RubricCompileStatus = 'Pending' | 'Ready' | 'Failed' | 'Missing';

export interface RubricLabIdentityDto {
  number: number;
  title: string;
  topic?: string | null;
}

export interface RubricCriterionDto {
  criterionId: string;
  enabled: boolean;
  component: RubricComponent;
  title: string;
  description: string;
  required: boolean;
  severityIfMissing: RubricSeverity;
  evidenceExpectation: string;
}

export interface RubricForbiddenPatternDto {
  patternId: string;
  component: RubricComponent;
  title: string;
  severity: RubricSeverity;
  description: string;
}

export interface LabRubricDto {
  labIdentity: RubricLabIdentityDto;
  criteria: RubricCriterionDto[];
  forbiddenOrWrongPatterns: RubricForbiddenPatternDto[];
  testingRequirements: string[];
  reportRequirements: string[];
  variantRules?: string | null;
  criticalFailConditions: string[];
  teacherGradingNote?: string | null;
}

export interface TeacherLabRubricResponse {
  labId: number;
  labNumber: number;
  labTitle: string;
  compileStatus: RubricCompileStatus;
  compileError?: string | null;
  rubricVersion: number;
  compiledAtUtc?: string | null;
  isRubricManuallyEdited: boolean;
  rubricUpdatedAtUtc?: string | null;
  rubricContentHash?: string | null;
  rubric?: LabRubricDto | null;
  parseError?: boolean;
}

export interface UpdateLabRubricRequest {
  expectedRubricVersion: number;
  rubric: LabRubricDto;
}

export interface UpdateLabRubricResponse {
  ok: boolean;
  reason?: string | null;
  rubricVersion?: number | null;
  errors?: string[] | null;
  warnings?: string[] | null;
}

export interface TeacherComponentSubmissionRowDto {
  submissionId: number;
  studentUserId: number;
  studentName: string;
  studentEmail: string;
  component: string;
  attemptNumber: number;
  originalFileName: string;
  fileSizeBytes: number;
  status: 'Processing' | 'Completed' | 'Failed';
  createdAtUtc: string;
  completedAtUtc?: string | null;
  reviewStatus?: ReviewStatus | null;
  issuesHigh?: number | null;
  issuesMedium?: number | null;
  issuesLow?: number | null;
}
