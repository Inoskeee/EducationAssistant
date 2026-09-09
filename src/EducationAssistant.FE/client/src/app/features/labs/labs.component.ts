import { Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { InternalApiService } from '../../core/internal-api.service';
import { AuthService } from '../../core/auth.service';
import {
  ComponentSubmissionDetailDto,
  ComponentSubmissionDto,
  LabWorkDto,
  SuspiciousFragmentDto,
  SuspiciousFragmentsResponseDto,
  TeacherComponentSubmissionRowDto,
  TeacherLabWorkDto,
} from '../../core/api.types';

// ── Schema v2.0 ───────────────────────────────────────────────────────────────

interface LabMeta {
  schema_version: string;
  language: string;
  document_title: string | null;
  assignment_hint: string | null;
  attempt_hint: number;
  analyzed_at_utc: string;
}

interface PriorityAction {
  action_id: string;
  title: string;
  why_it_matters: string;
  how_to_fix: string[];
  effort: 'S' | 'M' | 'L';
  expected_result: string;
  links: { type: string; ref: string }[];
}

interface ReportRecommendation {
  rec_id: string;
  title: string;
  where: { section: string; page: number };
  what_to_change: string;
  example_good: string;
  priority: 'low' | 'medium' | 'high';
}

interface CodeRecommendation {
  rec_id: string;
  title: string;
  where: { file: string; function: string; line: number };
  what_to_change: string;
  steps: string[];
  example_before: string;
  example_after: string;
  priority: 'low' | 'medium' | 'high';
}

interface StudentView {
  overall_summary: string;
  strengths: string[];
  priority_actions: PriorityAction[];
  report_feedback: { summary: string; recommendations: ReportRecommendation[] };
  code_feedback: { summary: string; recommendations: CodeRecommendation[] };
}

interface EvidenceItem {
  file: string | null;
  function: string | null;
  line_start: number | null;
  line_end: number | null;
  section: string | null;
  page: number | null;
  quote: string | null;
}

interface IssueItem {
  issue_id: string;
  domain: 'code' | 'report' | 'testing';
  severity: 'low' | 'medium' | 'high';
  category: string;
  topic_key: string;
  title: string;
  explanation: string;
  evidence: EvidenceItem[];
  recommendation: string;
  student_visible: boolean;
}

interface CriterionResult {
  criterion_id: string;
  title: string;
  component: 'code' | 'report' | 'both';
  status: 'met' | 'partial' | 'missing' | 'not_applicable' | 'unknown';
  evidence: EvidenceItem[];
  issue_ids: string[];
  notes: string;
  student_visible: boolean;
}

interface Review {
  criterion_results: CriterionResult[];
  issue_items: IssueItem[];
  code_observations?: {
    language_constructs?: { key: string; detected: boolean; count: number; notes: string }[];
    structure?: { all_in_main: boolean; has_decomposition: boolean; files: number; functions: number };
  };
  teacher_summary?: {
    strengths: string[];
    weaknesses: string[];
    next_topics_to_reteach: string[];
    risk_flags: string[];
  };
}

interface LabResult {
  meta: LabMeta;
  student_view: StudentView;
  review: Review;
}

// ── Component-specific upload state ───────────────────────────────────────────

interface ComponentUploadState {
  selectedFile: File | null;
  isDragOver: boolean;
  isUploading: boolean;
  uploadError: string | null;
  submissions: ComponentSubmissionDto[];
  submissionsLoading: boolean;
  submissionsError: string | null;
  pollingTimer: ReturnType<typeof setTimeout> | null;
}

function createComponentState(): ComponentUploadState {
  return {
    selectedFile: null,
    isDragOver: false,
    isUploading: false,
    uploadError: null,
    submissions: [],
    submissionsLoading: false,
    submissionsError: null,
    pollingTimer: null,
  };
}

// ── Constants ─────────────────────────────────────────────────────────────────

const CODE_TYPES = new Set(['application/zip', 'application/x-zip-compressed', 'application/x-zip', 'application/octet-stream']);
const REPORT_TYPES = new Set([
  'application/pdf',
  'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
]);
const MAX_SIZE_MB = 25;

const EFFORT_LABELS: Record<string, string> = { S: 'Быстро', M: 'Средне', L: 'Долго' };

const REVIEW_STATUS_LABELS: Record<string, string> = {
  ok: 'Без замечаний',
  has_remarks: 'Есть замечания',
  needs_attention: 'Требует исправлений',
  critical: 'Критичные проблемы',
  unknown: 'Результат неполный',
};

const CRITERION_STATUS_LABELS: Record<string, string> = {
  met: 'Выполнен',
  partial: 'Частично',
  missing: 'Не выполнен',
  not_applicable: 'Н/Д',
  unknown: 'Неизвестно',
};

type View = 'list' | 'lab-detail' | 'component-detail' | 'submission-detail' | 'teacher-lab-submissions';

@Component({
  standalone: true,
  selector: 'ea-labs',
  imports: [CommonModule],
  templateUrl: './labs.component.html',
  styleUrl: './labs.component.scss',
})
export class LabsComponent implements OnInit, OnDestroy {
  private readonly api = inject(InternalApiService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly sanitizer = inject(DomSanitizer);

  private readonly POLL_INTERVAL_MS = 7000;
  // Detail-view backoff: cache hits finish in ~1 s, but cold runs take 10–30 s.
  // Start fast so cache hits feel instant, then back off to spare the API.
  private readonly DETAIL_POLL_DELAYS_MS = [800, 1500, 3000, 5000, 7000];
  private detailPollAttempt = 0;

  readonly isTeacher = this.auth.isTeacher();

  // ── Navigation ──
  view = signal<View>('list');

  // ── Teacher lab list ──
  teacherLabs = signal<TeacherLabWorkDto[]>([]);
  teacherListLoading = signal(false);
  teacherListError = signal<string | null>(null);

  // ── Teacher: component submissions for a selected lab ──
  selectedTeacherLab = signal<TeacherLabWorkDto | null>(null);
  teacherComponentSubmissions = signal<TeacherComponentSubmissionRowDto[]>([]);
  teacherComponentFilter = signal<'all' | 'Code' | 'Report'>('all');
  teacherSubmissionsLoading = signal(false);
  teacherSubmissionsError = signal<string | null>(null);

  // ── Student lab list ──
  labWorks = signal<LabWorkDto[]>([]);
  listLoading = signal(false);
  listError = signal<string | null>(null);

  // ── Lab detail view ──
  selectedLab = signal<LabWorkDto | null>(null);
  isDownloading = signal(false);

  // Per-component upload state (signals over mutable objects)
  codeState = signal<ComponentUploadState>(createComponentState());
  reportState = signal<ComponentUploadState>(createComponentState());

  // ── Submission detail view ──
  activeComponent = signal<'code' | 'report' | null>(null);
  submissionDetail = signal<ComponentSubmissionDetailDto | null>(null);
  detailLoading = signal(false);
  parsedResult = signal<LabResult | null>(null);

  // ── Suspicious fragments (teacher only, for legacy view) ──
  suspiciousFragments = signal<SuspiciousFragmentDto[]>([]);
  suspiciousFragmentsState = signal<'loading' | 'loaded' | 'empty' | 'forbidden' | 'error'>('loading');
  suspiciousDetectionReason = signal<string | null>(null);
  showSuspiciousFragments = signal(false);

  readonly effortLabels = EFFORT_LABELS;
  readonly reviewStatusLabels = REVIEW_STATUS_LABELS;
  readonly criterionStatusLabels = CRITERION_STATUS_LABELS;

  ngOnInit(): void {
    if (this.isTeacher) {
      this.loadTeacherLabs();
    } else {
      this.loadLabWorks();
    }
  }

  ngOnDestroy(): void {
    this.stopAllPolling();
  }

  // ─── Teacher: lab list ────────────────────────────────────────────────────

  private loadTeacherLabs(): void {
    this.teacherListLoading.set(true);
    this.teacherListError.set(null);
    this.api.getTeacherLabWorks().subscribe({
      next: (labs) => { this.teacherLabs.set(labs); this.teacherListLoading.set(false); },
      error: () => { this.teacherListError.set('Не удалось загрузить список лабораторных'); this.teacherListLoading.set(false); },
    });
  }

  goToCreateLab(): void { void this.router.navigateByUrl('/labs/create'); }
  goToEditLab(lab: TeacherLabWorkDto): void { void this.router.navigate(['/labs/edit', lab.id]); }

  viewTeacherLabSubmissions(lab: TeacherLabWorkDto): void {
    this.selectedTeacherLab.set(lab);
    this.teacherComponentSubmissions.set([]);
    this.teacherComponentFilter.set('all');
    this.teacherSubmissionsError.set(null);
    this.view.set('teacher-lab-submissions');
    this.loadTeacherComponentSubmissions(lab.id);
  }

  private loadTeacherComponentSubmissions(labId: number): void {
    this.teacherSubmissionsLoading.set(true);
    this.api.getTeacherComponentSubmissions(labId).subscribe({
      next: (rows) => { this.teacherComponentSubmissions.set(rows); this.teacherSubmissionsLoading.set(false); },
      error: () => { this.teacherSubmissionsError.set('Не удалось загрузить список работ'); this.teacherSubmissionsLoading.set(false); },
    });
  }

  filteredTeacherSubmissions(): TeacherComponentSubmissionRowDto[] {
    const f = this.teacherComponentFilter();
    const all = this.teacherComponentSubmissions();
    return f === 'all' ? all : all.filter(r => r.component === f);
  }

  setTeacherFilter(filter: 'all' | 'Code' | 'Report'): void {
    this.teacherComponentFilter.set(filter);
  }

  goToTeacherLabList(): void {
    this.stopAllPolling();
    this.view.set('list');
    this.selectedTeacherLab.set(null);
    this.teacherComponentSubmissions.set([]);
    this.submissionDetail.set(null);
    this.parsedResult.set(null);
    this.suspiciousFragments.set([]);
  }

  openTeacherComponentSubmission(row: TeacherComponentSubmissionRowDto): void {
    this.stopAllPolling();
    this.detailLoading.set(true);
    this.parsedResult.set(null);
    this.submissionDetail.set(null);
    this.suspiciousFragments.set([]);
    this.suspiciousFragmentsState.set('loading');
    this.showSuspiciousFragments.set(false);
    this.view.set('submission-detail');

    this.api.getTeacherComponentSubmissionDetail(row.submissionId).subscribe({
      next: (detail) => {
        this.submissionDetail.set(detail);
        this.detailLoading.set(false);
        if (detail.result?.resultJson) {
          this.parsedResult.set(this.parseResult(detail.result.resultJson));
        }
        if (detail.status === 'Completed') {
          this.loadSuspiciousFragments(row.submissionId);
        } else {
          this.suspiciousFragmentsState.set('empty');
        }
      },
      error: () => { this.detailLoading.set(false); this.suspiciousFragmentsState.set('empty'); },
    });
  }

  goToTeacherSubmissionsList(): void {
    this.stopAllPolling();
    this.view.set('teacher-lab-submissions');
    this.submissionDetail.set(null);
    this.parsedResult.set(null);
    this.suspiciousFragments.set([]);
    this.suspiciousFragmentsState.set('loading');
    this.suspiciousDetectionReason.set(null);
    this.showSuspiciousFragments.set(false);
  }

  // ─── Student: lab list ────────────────────────────────────────────────────

  private loadLabWorks(): void {
    this.listLoading.set(true);
    this.listError.set(null);
    this.api.getLabWorks().subscribe({
      next: (labs) => { this.labWorks.set(labs); this.listLoading.set(false); },
      error: () => { this.listError.set('Не удалось загрузить список лабораторных работ'); this.listLoading.set(false); },
    });
  }

  selectLab(lab: LabWorkDto): void {
    this.stopAllPolling();
    this.selectedLab.set(lab);
    this.view.set('lab-detail');
    this.codeState.set(createComponentState());
    this.reportState.set(createComponentState());
    this.activeComponent.set(null);
  }

  goToList(): void {
    this.stopAllPolling();
    this.view.set('list');
    this.selectedLab.set(null);
    this.activeComponent.set(null);
    this.codeState.set(createComponentState());
    this.reportState.set(createComponentState());
  }

  selectComponent(component: 'code' | 'report'): void {
    this.stopAllPolling();
    this.activeComponent.set(component);
    if (component === 'code') this.codeState.set(createComponentState());
    else this.reportState.set(createComponentState());
    this.view.set('component-detail');
    this.loadComponentSubmissions(component);
  }

  goToLabDetail(): void {
    this.stopAllPolling();
    this.view.set('lab-detail');
    this.submissionDetail.set(null);
    this.parsedResult.set(null);
    this.activeComponent.set(null);
  }

  goToComponentDetail(): void {
    this.stopAllPolling();
    const component = this.activeComponent();
    if (!component) { this.goToLabDetail(); return; }
    this.view.set('component-detail');
    this.submissionDetail.set(null);
    this.parsedResult.set(null);
    this.loadComponentSubmissions(component);
  }

  // ─── Lab detail: per-component operations ────────────────────────────────

  private loadComponentSubmissions(component: 'code' | 'report', silent = false): void {
    const lab = this.selectedLab();
    if (!lab) return;

    const update = (partial: Partial<ComponentUploadState>) => {
      if (component === 'code') this.codeState.update(s => ({ ...s, ...partial }));
      else this.reportState.update(s => ({ ...s, ...partial }));
    };

    if (!silent) update({ submissionsLoading: true, submissionsError: null });

    this.api.getComponentSubmissions(lab.id, component).subscribe({
      next: (subs) => {
        update({ submissions: subs, submissionsLoading: false });
        this.scheduleComponentPollingIfNeeded(component, lab.id, subs);
      },
      error: () => {
        if (!silent) update({ submissionsError: 'Не удалось загрузить историю попыток', submissionsLoading: false });
      },
    });
  }

  private scheduleComponentPollingIfNeeded(
    component: 'code' | 'report', labId: number, subs: ComponentSubmissionDto[]
  ): void {
    // Don't override the detail-view polling timer while the user is watching a submission result.
    if (this.view() === 'submission-detail') return;

    const stateSignal = component === 'code' ? this.codeState : this.reportState;
    const state = stateSignal();
    if (state.pollingTimer !== null) clearTimeout(state.pollingTimer);

    const hasProcessing = subs.some(s => s.status === 'Processing');
    if (!hasProcessing) { stateSignal.update(s => ({ ...s, pollingTimer: null })); return; }

    const timer = setTimeout(() => {
      if (this.view() === 'component-detail' && this.selectedLab()?.id === labId) {
        this.loadComponentSubmissions(component, true);
      }
    }, this.POLL_INTERVAL_MS);
    stateSignal.update(s => ({ ...s, pollingTimer: timer }));
  }

  private stopAllPolling(): void {
    const stopState = (s: ComponentUploadState) => {
      if (s.pollingTimer !== null) clearTimeout(s.pollingTimer);
      return { ...s, pollingTimer: null };
    };
    this.codeState.update(stopState);
    this.reportState.update(stopState);
    this.detailPollAttempt = 0;
  }

  // ── File drop / upload per component ─────────────────────────────────────

  onDragOver(event: DragEvent, component: 'code' | 'report'): void {
    event.preventDefault();
    this.updateComponentState(component, { isDragOver: true });
  }

  onDragLeave(component: 'code' | 'report'): void {
    this.updateComponentState(component, { isDragOver: false });
  }

  onDrop(event: DragEvent, component: 'code' | 'report'): void {
    event.preventDefault();
    this.updateComponentState(component, { isDragOver: false });
    const file = event.dataTransfer?.files[0];
    if (file) this.setComponentFile(component, file);
  }

  onFileSelected(event: Event, component: 'code' | 'report'): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) this.setComponentFile(component, file);
    input.value = '';
  }

  private setComponentFile(component: 'code' | 'report', file: File): void {
    const allowedTypes = component === 'code' ? CODE_TYPES : REPORT_TYPES;
    const typeLabel = component === 'code' ? '.zip' : '.pdf, .docx';

    if (!allowedTypes.has(file.type) && !(component === 'code' && file.name.toLowerCase().endsWith('.zip'))) {
      this.updateComponentState(component, {
        uploadError: `Неподдерживаемый формат. Для ${component === 'code' ? 'кода' : 'отчёта'} загрузите: ${typeLabel}`,
        selectedFile: null,
      });
      return;
    }
    if (file.size > MAX_SIZE_MB * 1024 * 1024) {
      this.updateComponentState(component, {
        uploadError: `Файл слишком большой. Максимум ${MAX_SIZE_MB} МБ.`,
        selectedFile: null,
      });
      return;
    }
    this.updateComponentState(component, { selectedFile: file, uploadError: null });
  }

  clearComponentFile(component: 'code' | 'report'): void {
    this.updateComponentState(component, { selectedFile: null, uploadError: null });
  }

  submitComponent(component: 'code' | 'report'): void {
    const state = component === 'code' ? this.codeState() : this.reportState();
    const lab = this.selectedLab();
    if (!state.selectedFile || !lab) return;

    this.updateComponentState(component, { isUploading: true, uploadError: null });

    this.api.analyzeComponent(lab.id, component, state.selectedFile).subscribe({
      next: (res) => {
        this.updateComponentState(component, { isUploading: false, selectedFile: null });
        if (res.ok && res.queued && res.submissionId) {
          this.loadComponentSubmissions(component);
          this.openComponentSubmissionById(component, res.submissionId);
        } else if (res.error === 'attempt_limit_reached') {
          this.updateComponentState(component, { uploadError: 'Достигнут лимит попыток для этого компонента' });
          this.loadLabWorks();
        } else {
          this.updateComponentState(component, { uploadError: res.error ?? 'Ошибка при отправке' });
        }
      },
      error: (err) => {
        this.updateComponentState(component, { isUploading: false });
        const errBody = err?.error;
        const errMsg = errBody?.error === 'attempt_limit_reached'
          ? 'Достигнут лимит попыток'
          : this.mapComponentError(errBody?.error) ?? errBody?.error ?? err?.message ?? 'Ошибка запроса';
        this.updateComponentState(component, { uploadError: errMsg });
      },
    });
  }

  openComponentSubmission(component: 'code' | 'report', sub: ComponentSubmissionDto): void {
    this.openComponentSubmissionById(component, sub.id);
  }

  private openComponentSubmissionById(component: 'code' | 'report', id: number): void {
    this.stopAllPolling();
    this.detailPollAttempt = 0;
    this.detailLoading.set(true);
    this.parsedResult.set(null);
    this.submissionDetail.set(null);
    this.activeComponent.set(component);
    this.view.set('submission-detail');

    this.api.getComponentSubmissionDetail(id).subscribe({
      next: (detail) => {
        this.submissionDetail.set(detail);
        this.detailLoading.set(false);
        if (detail.result?.resultJson) {
          this.parsedResult.set(this.parseResult(detail.result.resultJson));
        }
        if (detail.status === 'Processing') this.scheduleDetailPoll(component, id);
      },
      error: () => { this.detailLoading.set(false); },
    });
  }

  private refreshComponentDetail(component: 'code' | 'report', id: number): void {
    this.api.getComponentSubmissionDetail(id).subscribe({
      next: (detail) => {
        this.submissionDetail.set(detail);
        if (detail.result?.resultJson) this.parsedResult.set(this.parseResult(detail.result.resultJson));
        if (detail.status === 'Processing') this.scheduleDetailPoll(component, id);
        else this.detailPollAttempt = 0;
      },
      error: () => {},
    });
  }

  private scheduleDetailPoll(component: 'code' | 'report', id: number): void {
    const delays = this.DETAIL_POLL_DELAYS_MS;
    const delay = delays[Math.min(this.detailPollAttempt, delays.length - 1)];
    this.detailPollAttempt++;
    const lab = this.selectedLab();
    const timer = setTimeout(() => {
      this.refreshComponentDetail(component, id);
      if (lab) this.loadComponentSubmissions(component, true);
    }, delay);
    const stateSignal = component === 'code' ? this.codeState : this.reportState;
    stateSignal.update(s => ({ ...s, pollingTimer: timer }));
  }

  // ── File download ─────────────────────────────────────────────────────────

  downloadAssignmentFile(): void {
    const lab = this.selectedLab();
    if (!lab || !lab.hasAssignmentFile) return;

    this.isDownloading.set(true);
    this.api.downloadAssignmentFile(lab.id).subscribe({
      next: (response) => {
        this.isDownloading.set(false);
        const blob = response.body;
        if (!blob) return;

        const cd = response.headers.get('Content-Disposition') ?? '';
        const match = cd.match(/filename\*?=(?:UTF-8'')?["']?([^"';]+)/i);
        const fileName = match?.[1] ?? `lab-${lab.number}-assignment`;

        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = decodeURIComponent(fileName);
        a.click();
        URL.revokeObjectURL(url);
      },
      error: () => { this.isDownloading.set(false); },
    });
  }

  // ─── Suspicious fragments (legacy teacher view) ───────────────────────────

  private loadSuspiciousFragments(submissionId: number, skipAutoRedetect = false): void {
    this.suspiciousFragmentsState.set('loading');
    this.suspiciousFragments.set([]);
    this.suspiciousDetectionReason.set(null);

    this.api.getSubmissionSuspiciousFragments(submissionId).subscribe({
      next: (response: SuspiciousFragmentsResponseDto) => {
        const fragments = response.fragments ?? [];
        const reason = response.detectionReason ?? null;

        if (!skipAutoRedetect && fragments.length === 0 &&
            (reason === 'parse_error_teacher_view_missing' || reason === 'parse_error')) {
          this.api.redetectSuspiciousFragments(submissionId).subscribe({
            next: () => this.loadSuspiciousFragments(submissionId, true),
            error: () => this.suspiciousFragmentsState.set('error'),
          });
          return;
        }

        this.suspiciousFragments.set(fragments);
        this.suspiciousDetectionReason.set(reason);
        this.suspiciousFragmentsState.set(fragments.length > 0 ? 'loaded' : 'empty');
        if (fragments.length > 0) this.showSuspiciousFragments.set(true);
      },
      error: (err) => {
        this.suspiciousFragments.set([]);
        this.suspiciousFragmentsState.set(err?.status === 403 ? 'forbidden' : 'error');
      },
    });
  }

  toggleSuspiciousFragments(): void { this.showSuspiciousFragments.update(v => !v); }

  fragmentRiskLevel(level: string | null | undefined): 'high' | 'medium' | 'low' {
    return level === 'high' ? 'high' : level === 'medium' ? 'medium' : 'low';
  }

  fragmentRiskLabel(level: string | null | undefined): string {
    const l = this.fragmentRiskLevel(level);
    return l === 'high' ? 'Высокий' : l === 'medium' ? 'Средний' : 'Низкий';
  }

  fragmentSignalLabel(signal: string): string {
    const map: Record<string, string> = {
      style_shift: 'Смена стиля',
      naming_anomaly: 'Аномалия именования',
      complexity_spike: 'Аномальная сложность',
      semantic_mismatch: 'Семантическое несоответствие',
      llm_pattern: 'LLM-паттерн',
      consistency: 'Непоследовательность',
    };
    return map[signal] ?? signal;
  }

  fragmentCategoryLabel(category: string): string {
    const map: Record<string, string> = {
      style_shift: 'Смена стиля',
      naming_anomaly: 'Аномалия именования',
      complexity_spike: 'Аномальная сложность',
      semantic_mismatch: 'Семантическое несоответствие',
      llm_pattern: 'LLM-паттерн',
      consistency: 'Непоследовательность',
      structure_mismatch: 'Структурное несоответствие',
      semantic_inconsistency: 'Семантическое противоречие',
      generation_artifacts: 'Артефакты генерации',
    };
    return map[category] ?? category;
  }

  fragmentLocationLabel(f: SuspiciousFragmentDto): string {
    const parts: string[] = [];
    if (f.filePath) parts.push(f.filePath);
    if (f.functionName) parts.push(`${f.functionName}()`);
    if (f.lineStart != null) parts.push(f.lineEnd != null ? `строки ${f.lineStart}–${f.lineEnd}` : `строка ${f.lineStart}`);
    if (f.section) parts.push(`секция: ${f.section}`);
    if (f.page != null) parts.push(`стр. ${f.page}`);
    return parts.join(', ') || 'Не указано';
  }

  copyExcerpt(excerpt: string): void { navigator.clipboard.writeText(excerpt).catch(() => {}); }

  // ─── Helpers ─────────────────────────────────────────────────────────────

  private updateComponentState(component: 'code' | 'report', partial: Partial<ComponentUploadState>): void {
    if (component === 'code') this.codeState.update(s => ({ ...s, ...partial }));
    else this.reportState.update(s => ({ ...s, ...partial }));
  }

  teacherReviewStatusClass(row: TeacherComponentSubmissionRowDto): string {
    return row.reviewStatus ? `review-${row.reviewStatus}` : '';
  }

  componentLabel(component: string): string {
    const lower = component.toLowerCase();
    if (lower === 'code') return 'Код';
    if (lower === 'report') return 'Отчёт';
    return component;
  }

  safeHtml(html: string | null | undefined): SafeHtml {
    return this.sanitizer.bypassSecurityTrustHtml(html ?? '');
  }

  fileTypeLabel(file: File): string {
    if (file.type.includes('pdf')) return 'PDF';
    if (file.type.includes('docx') || file.type.includes('wordprocessingml')) return 'DOCX';
    if (file.type.includes('zip') || file.name.toLowerCase().endsWith('.zip')) return 'ZIP';
    return file.type;
  }

  fileSizeLabel(bytes: number | File): string {
    const size = bytes instanceof File ? bytes.size : bytes;
    const kb = size / 1024;
    return kb < 1024 ? `${kb.toFixed(0)} КБ` : `${(kb / 1024).toFixed(1)} МБ`;
  }

  statusLabel(status: string): string {
    switch (status) {
      case 'Processing': return 'Обработка…';
      case 'Completed': return 'Завершено';
      case 'Failed': return 'Ошибка';
      default: return status;
    }
  }

  attemptsLabel(component: 'code' | 'report', lab: LabWorkDto): string {
    const used = component === 'code' ? lab.codeAttemptsUsed : lab.reportAttemptsUsed;
    const allowed = lab.attemptsAllowed ?? lab.defaultMaxAttempts;
    return `${used} из ${allowed} попыток`;
  }

  attemptsArray(allowed: number): number[] {
    return Array.from({ length: Math.min(allowed, 8) }, (_, i) => i);
  }

  canSubmitComponent(component: 'code' | 'report', lab: LabWorkDto): boolean {
    const used = component === 'code' ? lab.codeAttemptsUsed : lab.reportAttemptsUsed;
    const allowed = lab.attemptsAllowed ?? lab.defaultMaxAttempts;
    return used < allowed;
  }

  streamsLabel(lab: TeacherLabWorkDto): string {
    return lab.assignedStreams.map(s => s.streamCode).join(', ') || 'Нет потоков';
  }

  showReportSection(): boolean {
    const component = this.submissionDetail()?.component?.toLowerCase();
    return !component || component === 'report';
  }

  showCodeSection(): boolean {
    const component = this.submissionDetail()?.component?.toLowerCase();
    return !component || component === 'code';
  }

  reviewStatusLabel(status: string | null | undefined): string {
    return REVIEW_STATUS_LABELS[status ?? ''] ?? '';
  }

  reviewStatusClass(status: string | null | undefined): string {
    return status ? `review-${status}` : 'review-unknown';
  }

  severityLabel(severity: string): string {
    return severity === 'high' ? 'Высокий' : severity === 'medium' ? 'Средний' : 'Низкий';
  }

  evidenceLabel(evidence: EvidenceItem): string {
    const parts: string[] = [];
    if (evidence.file) parts.push(evidence.file);
    if (evidence.function) parts.push(`${evidence.function}()`);
    if (evidence.line_start != null)
      parts.push(evidence.line_end != null ? `строки ${evidence.line_start}–${evidence.line_end}` : `строка ${evidence.line_start}`);
    if (evidence.section) parts.push(`секция: ${evidence.section}`);
    if (evidence.page != null) parts.push(`стр. ${evidence.page}`);
    return parts.join(', ') || 'Место не указано';
  }

  // ── Issue card helpers ────────────────────────────────────────────────────

  firstEvidence(issue: IssueItem): EvidenceItem | null {
    return issue.evidence?.[0] ?? null;
  }

  firstQuote(issue: IssueItem): string | null {
    return issue.evidence?.find(e => !!e.quote)?.quote ?? null;
  }

  hasIssueLocation(issue: IssueItem): boolean {
    const e = this.firstEvidence(issue);
    if (!e) return false;
    return !!(e.file || e.function || e.line_start != null || e.section || e.page != null);
  }

  // ── Diff helpers (code recommendations) ───────────────────────────────────

  private splitLines(text: string | null | undefined): string[] {
    if (!text) return [];
    return text.replace(/\r\n?/g, '\n').replace(/\n+$/, '').split('\n');
  }

  diffLines(rec: CodeRecommendation): { num: number; sign: '-' | '+' | ' '; text: string }[] {
    const start = rec.where?.line && rec.where.line > 0 ? rec.where.line : 1;
    const before = this.splitLines(rec.example_before);
    const after = this.splitLines(rec.example_after);
    const out: { num: number; sign: '-' | '+' | ' '; text: string }[] = [];
    let n = start;
    for (const t of before) out.push({ num: n++, sign: '-', text: t });
    for (const t of after) out.push({ num: n++, sign: '+', text: t });
    return out;
  }

  hasCodeDiff(rec: CodeRecommendation): boolean {
    return !!(rec.example_before || rec.example_after);
  }

  codeRecLocation(rec: CodeRecommendation): string {
    const parts: string[] = [];
    if (rec.where?.file) parts.push(rec.where.file);
    if (rec.where?.function) parts.push(`${rec.where.function}()`);
    if (rec.where?.line && rec.where.line > 0) parts.push(`строка ${rec.where.line}`);
    return parts.join(' · ');
  }

  reportRecLocation(rec: ReportRecommendation): string {
    const parts: string[] = [];
    if (rec.where?.section) parts.push(`Раздел: ${rec.where.section}`);
    if (rec.where?.page && rec.where.page > 0) parts.push(`стр. ${rec.where.page}`);
    return parts.join(' · ');
  }

  // ── Criterion helpers ─────────────────────────────────────────────────────

  criterionGlyph(status: string): string {
    switch (status) {
      case 'met': return '✓';
      case 'partial': return '◐';
      case 'missing': return '✕';
      case 'not_applicable': return '—';
      default: return '?';
    }
  }

  criterionTitleOrFallback(cr: CriterionResult): string {
    if (cr.title?.trim()) return cr.title;
    switch (cr.status) {
      case 'met': return 'Критерий выполнен';
      case 'partial': return 'Критерий выполнен частично';
      case 'missing': return 'Критерий не выполнен';
      case 'not_applicable': return 'Критерий неприменим';
      default: return 'Критерий задания';
    }
  }

  criterionNoteLabel(status: string): string {
    switch (status) {
      case 'met': return 'Что сделано';
      case 'partial': return 'Чего не хватает';
      case 'missing': return 'Что не выполнено';
      case 'not_applicable': return 'Комментарий';
      default: return 'Комментарий';
    }
  }

  criterionNoteFallback(status: string): string {
    switch (status) {
      case 'met': return 'AI подтвердил выполнение, но не оставил детальный комментарий.';
      case 'partial': return 'AI отметил частичное выполнение, но не уточнил, что именно нужно доделать.';
      case 'missing': return 'AI не нашёл реализации этого критерия в работе.';
      case 'not_applicable': return 'Критерий не применим к данной работе.';
      default: return 'Статус критерия определить не удалось.';
    }
  }

  evidenceHasLocation(ev: EvidenceItem): boolean {
    return !!(ev.file || ev.function || ev.line_start != null || ev.section || ev.page != null);
  }

  hasAnyEvidenceContent(crs: CriterionResult): boolean {
    return (crs.evidence ?? []).some(ev => ev.quote || this.evidenceHasLocation(ev));
  }

  criterionStatusClass(status: string): string {
    return `criterion-${status}`;
  }

  issuesByGroupSeverity(issues: IssueItem[], component: string | null | undefined): { high: IssueItem[]; medium: IssueItem[]; low: IssueItem[] } {
    const comp = component?.toLowerCase();
    const filtered = issues.filter(i => {
      if (!i.student_visible) return false;
      if (comp === 'code') return i.domain !== 'report';
      if (comp === 'report') return i.domain !== 'code';
      return true;
    });
    return {
      high:   filtered.filter(i => i.severity === 'high'),
      medium: filtered.filter(i => i.severity === 'medium'),
      low:    filtered.filter(i => i.severity === 'low'),
    };
  }

  private mapComponentError(error: string | null | undefined): string | null {
    switch (error) {
      case 'invalid_format_for_component': return 'Неверный формат файла для данного компонента';
      case 'component_not_enabled': return 'Этот компонент недоступен для данной лабораторной';
      case 'lab_not_found': return 'Лабораторная не найдена';
      case 'attempt_limit_reached': return 'Достигнут лимит попыток';
      default: return null;
    }
  }

  private parseResult(raw: string): LabResult {
    let json = raw.replace(/^```(?:json)?\s*/i, '').replace(/\s*```$/, '').trim();
    const match = json.match(/\{[\s\S]*\}/);
    if (match) json = match[0];
    const parsed = JSON.parse(json) as Record<string, unknown>;

    const result = parsed as unknown as LabResult;

    if (!result.review) {
      result.review = { criterion_results: [], issue_items: [] };
    }
    if (!result.review.criterion_results) result.review.criterion_results = [];
    if (!result.review.issue_items) result.review.issue_items = [];

    if (!result.student_view) {
      result.student_view = {
        overall_summary: '',
        strengths: [],
        priority_actions: [],
        report_feedback: { summary: '', recommendations: [] },
        code_feedback: { summary: '', recommendations: [] },
      };
    }
    if (!result.student_view.strengths) result.student_view.strengths = [];
    if (!result.student_view.priority_actions) result.student_view.priority_actions = [];
    if (!result.student_view.report_feedback) result.student_view.report_feedback = { summary: '', recommendations: [] };
    if (!result.student_view.report_feedback.recommendations) result.student_view.report_feedback.recommendations = [];
    if (!result.student_view.code_feedback) result.student_view.code_feedback = { summary: '', recommendations: [] };
    if (!result.student_view.code_feedback.recommendations) result.student_view.code_feedback.recommendations = [];

    if (!result.meta) result.meta = { schema_version: '', language: '', document_title: null, assignment_hint: null, attempt_hint: 0, analyzed_at_utc: '' };

    return result;
  }
}
