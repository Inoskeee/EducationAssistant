import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { InternalApiService } from '../../core/internal-api.service';
import {
  LabRubricDto,
  RubricComponent,
  RubricCriterionDto,
  RubricForbiddenPatternDto,
  RubricSeverity,
  TeacherLabRubricResponse,
} from '../../core/api.types';

type ComponentFilter = 'all' | 'code' | 'report' | 'both' | 'disabled';
type SeverityFilter = 'all' | RubricSeverity;

interface EditableCriterion extends RubricCriterionDto {
  uiId: string;            // local-only id for *ngFor tracking + editing
  isEditing: boolean;
  isNew: boolean;
}

interface EditableForbidden extends RubricForbiddenPatternDto {
  uiId: string;
  isEditing: boolean;
  isNew: boolean;
}

@Component({
  standalone: true,
  selector: 'ea-teacher-lab-rubric',
  imports: [CommonModule, FormsModule],
  templateUrl: './teacher-lab-rubric.component.html',
  styleUrl: './teacher-lab-rubric.component.scss',
})
export class TeacherLabRubricComponent implements OnInit, OnDestroy {
  private readonly api = inject(InternalApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  // ── State ──────────────────────────────────────────────────────────────────
  labId = signal<number | null>(null);
  loading = signal(true);
  saving = signal(false);
  loadError = signal<string | null>(null);
  saveError = signal<string | null>(null);
  validationErrors = signal<string[]>([]);
  saveSuccess = signal(false);
  pendingPolling = signal(false);

  meta = signal<TeacherLabRubricResponse | null>(null);

  // Working copy of rubric — edits live here until "Save".
  identityNumber = signal(0);
  identityTitle = signal('');
  identityTopic = signal<string | null>(null);

  criteria = signal<EditableCriterion[]>([]);
  forbidden = signal<EditableForbidden[]>([]);
  testingRequirements = signal<string[]>([]);
  reportRequirements = signal<string[]>([]);
  variantRules = signal<string | null>(null);
  criticalFailConditions = signal<string[]>([]);
  teacherGradingNote = signal<string | null>(null);

  // Filters
  searchQuery = signal('');
  componentFilter = signal<ComponentFilter>('all');
  severityFilter = signal<SeverityFilter>('all');

  // Confirmations
  confirmDeleteCriterionId = signal<string | null>(null);
  confirmDeleteForbiddenId = signal<string | null>(null);

  isDirty = signal(false);

  private pollingTimer: ReturnType<typeof setTimeout> | null = null;

  // ── Computed ───────────────────────────────────────────────────────────────
  readonly summaryStats = computed(() => {
    const list = this.criteria();
    return {
      total: list.length,
      enabled: list.filter(c => c.enabled).length,
      disabled: list.filter(c => !c.enabled).length,
      required: list.filter(c => c.required).length,
      high: list.filter(c => c.severityIfMissing === 'high').length,
      code: list.filter(c => c.component === 'code').length,
      report: list.filter(c => c.component === 'report').length,
      both: list.filter(c => c.component === 'both').length,
    };
  });

  readonly filteredCriteria = computed(() => {
    const q = this.searchQuery().trim().toLowerCase();
    const cf = this.componentFilter();
    const sf = this.severityFilter();
    return this.criteria().filter(c => {
      if (cf === 'disabled' && c.enabled) return false;
      if (cf !== 'all' && cf !== 'disabled' && c.component !== cf) return false;
      if (sf !== 'all' && c.severityIfMissing !== sf) return false;
      if (q) {
        const hay = `${c.criterionId} ${c.title} ${c.description}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      return true;
    });
  });

  readonly statusLabel = computed(() => {
    const m = this.meta();
    if (!m) return '';
    switch (m.compileStatus) {
      case 'Ready': return m.isRubricManuallyEdited ? 'Готов · отредактирован вручную' : 'Готов';
      case 'Pending': return 'Формируется';
      case 'Failed': return 'Ошибка';
      case 'Missing': return 'Не сформирован';
      default: return m.compileStatus;
    }
  });

  // ── Lifecycle ──────────────────────────────────────────────────────────────
  ngOnInit(): void {
    const idParam = this.route.snapshot.paramMap.get('id');
    if (!idParam) {
      this.loadError.set('Не указан идентификатор лабораторной');
      this.loading.set(false);
      return;
    }
    const id = parseInt(idParam, 10);
    if (Number.isNaN(id)) {
      this.loadError.set('Некорректный идентификатор');
      this.loading.set(false);
      return;
    }
    this.labId.set(id);
    this.load();
  }

  ngOnDestroy(): void {
    this.stopPolling();
  }

  // ── Loading ────────────────────────────────────────────────────────────────
  load(): void {
    const id = this.labId();
    if (id === null) return;

    this.loading.set(true);
    this.loadError.set(null);
    this.api.getTeacherLabRubric(id).subscribe({
      next: (resp) => {
        this.meta.set(resp);
        this.applyResponse(resp);
        this.loading.set(false);
        if (resp.compileStatus === 'Pending') this.startPollingIfNeeded();
        else this.stopPolling();
      },
      error: (err) => {
        if (err?.status === 403) this.loadError.set('Доступ запрещён');
        else if (err?.status === 404) this.loadError.set('Лабораторная не найдена');
        else this.loadError.set('Не удалось загрузить рубрикатор');
        this.loading.set(false);
      },
    });
  }

  private applyResponse(resp: TeacherLabRubricResponse): void {
    const r = resp.rubric ?? null;
    if (!r) {
      this.identityNumber.set(resp.labNumber);
      this.identityTitle.set(resp.labTitle);
      this.identityTopic.set(null);
      this.criteria.set([]);
      this.forbidden.set([]);
      this.testingRequirements.set([]);
      this.reportRequirements.set([]);
      this.variantRules.set(null);
      this.criticalFailConditions.set([]);
      this.teacherGradingNote.set(null);
    } else {
      this.identityNumber.set(r.labIdentity?.number ?? resp.labNumber);
      this.identityTitle.set(r.labIdentity?.title ?? resp.labTitle);
      this.identityTopic.set(r.labIdentity?.topic ?? null);
      this.criteria.set(r.criteria.map((c, i) => ({
        ...c,
        uiId: this.uid('crit', i),
        isEditing: false,
        isNew: false,
      })));
      this.forbidden.set(r.forbiddenOrWrongPatterns.map((p, i) => ({
        ...p,
        uiId: this.uid('bad', i),
        isEditing: false,
        isNew: false,
      })));
      this.testingRequirements.set([...r.testingRequirements]);
      this.reportRequirements.set([...r.reportRequirements]);
      this.variantRules.set(r.variantRules ?? null);
      this.criticalFailConditions.set([...r.criticalFailConditions]);
      this.teacherGradingNote.set(r.teacherGradingNote ?? null);
    }
    this.isDirty.set(false);
    this.saveSuccess.set(false);
    this.saveError.set(null);
    this.validationErrors.set([]);
  }

  // ── Polling for Pending ────────────────────────────────────────────────────
  private startPollingIfNeeded(): void {
    if (this.pendingPolling()) return;
    this.pendingPolling.set(true);
    this.scheduleNextPoll();
  }

  private scheduleNextPoll(): void {
    this.pollingTimer = setTimeout(() => {
      const id = this.labId();
      if (id === null) return;
      this.api.getTeacherLabRubric(id).subscribe({
        next: (resp) => {
          this.meta.set(resp);
          if (resp.compileStatus !== 'Pending') {
            this.applyResponse(resp);
            this.stopPolling();
          } else {
            this.scheduleNextPoll();
          }
        },
        error: () => this.scheduleNextPoll(),
      });
    }, 6000);
  }

  private stopPolling(): void {
    this.pendingPolling.set(false);
    if (this.pollingTimer) {
      clearTimeout(this.pollingTimer);
      this.pollingTimer = null;
    }
  }

  // ── Filters ────────────────────────────────────────────────────────────────
  onSearchInput(value: string): void { this.searchQuery.set(value); }
  setComponentFilter(f: ComponentFilter): void { this.componentFilter.set(f); }
  setSeverityFilter(f: SeverityFilter): void { this.severityFilter.set(f); }

  // ── Criteria CRUD ──────────────────────────────────────────────────────────
  toggleCriterionEnabled(uiId: string): void {
    this.criteria.update(list => list.map(c => c.uiId === uiId ? { ...c, enabled: !c.enabled } : c));
    this.markDirty();
  }

  startEditCriterion(uiId: string): void {
    this.criteria.update(list => list.map(c => ({ ...c, isEditing: c.uiId === uiId })));
  }

  cancelEditCriterion(uiId: string): void {
    const list = this.criteria();
    const target = list.find(c => c.uiId === uiId);
    if (target?.isNew) {
      // discard unsaved new criterion
      this.criteria.set(list.filter(c => c.uiId !== uiId));
    } else {
      this.criteria.update(l => l.map(c => c.uiId === uiId ? { ...c, isEditing: false } : c));
    }
  }

  applyCriterionEdit(uiId: string, patch: Partial<RubricCriterionDto>): void {
    this.criteria.update(list => list.map(c => c.uiId === uiId
      ? { ...c, ...patch, isEditing: false, isNew: false }
      : c));
    this.markDirty();
  }

  requestDeleteCriterion(uiId: string): void { this.confirmDeleteCriterionId.set(uiId); }
  cancelDeleteCriterion(): void { this.confirmDeleteCriterionId.set(null); }

  confirmDeleteCriterion(): void {
    const uiId = this.confirmDeleteCriterionId();
    if (uiId === null) return;
    this.criteria.update(list => list.filter(c => c.uiId !== uiId));
    this.confirmDeleteCriterionId.set(null);
    this.markDirty();
  }

  addCriterion(): void {
    const id = this.nextManualCriterionId();
    const newOne: EditableCriterion = {
      uiId: this.uid('crit-new', this.criteria().length),
      criterionId: id,
      enabled: true,
      component: 'both',
      title: '',
      description: '',
      required: true,
      severityIfMissing: 'medium',
      evidenceExpectation: '',
      isEditing: true,
      isNew: true,
    };
    this.criteria.update(list => [...list, newOne]);
    this.markDirty();
  }

  // ── Forbidden patterns CRUD ────────────────────────────────────────────────
  startEditForbidden(uiId: string): void {
    this.forbidden.update(list => list.map(p => ({ ...p, isEditing: p.uiId === uiId })));
  }

  cancelEditForbidden(uiId: string): void {
    const list = this.forbidden();
    const target = list.find(p => p.uiId === uiId);
    if (target?.isNew) {
      this.forbidden.set(list.filter(p => p.uiId !== uiId));
    } else {
      this.forbidden.update(l => l.map(p => p.uiId === uiId ? { ...p, isEditing: false } : p));
    }
  }

  applyForbiddenEdit(uiId: string, patch: Partial<RubricForbiddenPatternDto>): void {
    this.forbidden.update(list => list.map(p => p.uiId === uiId
      ? { ...p, ...patch, isEditing: false, isNew: false }
      : p));
    this.markDirty();
  }

  requestDeleteForbidden(uiId: string): void { this.confirmDeleteForbiddenId.set(uiId); }
  cancelDeleteForbidden(): void { this.confirmDeleteForbiddenId.set(null); }

  confirmDeleteForbidden(): void {
    const uiId = this.confirmDeleteForbiddenId();
    if (uiId === null) return;
    this.forbidden.update(list => list.filter(p => p.uiId !== uiId));
    this.confirmDeleteForbiddenId.set(null);
    this.markDirty();
  }

  addForbiddenPattern(): void {
    const id = this.nextManualPatternId();
    const newOne: EditableForbidden = {
      uiId: this.uid('bad-new', this.forbidden().length),
      patternId: id,
      component: 'both',
      title: '',
      severity: 'medium',
      description: '',
      isEditing: true,
      isNew: true,
    };
    this.forbidden.update(list => [...list, newOne]);
    this.markDirty();
  }

  // ── String list helpers ────────────────────────────────────────────────────
  addStringItem(target: 'testing' | 'report' | 'critical'): void {
    const sig = this.signalForList(target);
    sig.update(arr => [...arr, '']);
    this.markDirty();
  }

  updateStringItem(target: 'testing' | 'report' | 'critical', index: number, value: string): void {
    const sig = this.signalForList(target);
    sig.update(arr => arr.map((v, i) => i === index ? value : v));
    this.markDirty();
  }

  removeStringItem(target: 'testing' | 'report' | 'critical', index: number): void {
    const sig = this.signalForList(target);
    sig.update(arr => arr.filter((_, i) => i !== index));
    this.markDirty();
  }

  private signalForList(target: 'testing' | 'report' | 'critical') {
    return target === 'testing' ? this.testingRequirements
         : target === 'report'  ? this.reportRequirements
         : this.criticalFailConditions;
  }

  setVariantRules(value: string): void {
    this.variantRules.set(value.trim().length === 0 ? null : value);
    this.markDirty();
  }

  setTeacherGradingNote(value: string): void {
    this.teacherGradingNote.set(value.trim().length === 0 ? null : value);
    this.markDirty();
  }

  // ── Save ───────────────────────────────────────────────────────────────────
  cancelChanges(): void {
    const m = this.meta();
    if (m) this.applyResponse(m);
  }

  save(): void {
    const id = this.labId();
    const m = this.meta();
    if (id === null || m === null) return;

    this.saving.set(true);
    this.saveError.set(null);
    this.saveSuccess.set(false);
    this.validationErrors.set([]);

    const rubric: LabRubricDto = {
      labIdentity: {
        number: this.identityNumber(),
        title: this.identityTitle(),
        topic: this.identityTopic(),
      },
      criteria: this.criteria().map(c => ({
        criterionId: c.criterionId,
        enabled: c.enabled,
        component: c.component,
        title: c.title,
        description: c.description,
        required: c.required,
        severityIfMissing: c.severityIfMissing,
        evidenceExpectation: c.evidenceExpectation,
      })),
      forbiddenOrWrongPatterns: this.forbidden().map(p => ({
        patternId: p.patternId,
        component: p.component,
        title: p.title,
        severity: p.severity,
        description: p.description,
      })),
      testingRequirements: this.testingRequirements().filter(s => s.trim().length > 0),
      reportRequirements: this.reportRequirements().filter(s => s.trim().length > 0),
      variantRules: this.variantRules(),
      criticalFailConditions: this.criticalFailConditions().filter(s => s.trim().length > 0),
      teacherGradingNote: this.teacherGradingNote(),
    };

    this.api.updateTeacherLabRubric(id, {
      expectedRubricVersion: m.rubricVersion,
      rubric,
    }).subscribe({
      next: (resp) => {
        this.saving.set(false);
        if (!resp.ok) {
          this.saveError.set(this.translateReason(resp.reason));
          this.validationErrors.set(resp.errors ?? []);
        } else {
          this.saveSuccess.set(true);
          this.load();
        }
      },
      error: (err) => {
        this.saving.set(false);
        if (err?.status === 409) {
          this.saveError.set('Рубрикатор был изменён в другом окне. Обновите страницу, чтобы не потерять данные.');
        } else if (err?.status === 400 && err.error?.errors) {
          this.saveError.set('Не удалось сохранить рубрикатор: проверьте поля.');
          this.validationErrors.set(err.error.errors as string[]);
        } else {
          this.saveError.set('Не удалось сохранить рубрикатор');
        }
      },
    });
  }

  private translateReason(reason?: string | null): string {
    if (!reason) return 'Не удалось сохранить рубрикатор';
    if (reason === 'version_conflict') return 'Рубрикатор был изменён в другом окне. Обновите страницу.';
    if (reason === 'validation_failed') return 'Проверьте поля рубрикатора';
    return reason;
  }

  // ── Navigation ─────────────────────────────────────────────────────────────
  goBack(): void { void this.router.navigateByUrl('/labs'); }

  // ── Labels ─────────────────────────────────────────────────────────────────
  componentLabel(c: RubricComponent): string {
    return c === 'code' ? 'Код' : c === 'report' ? 'Отчёт' : 'Код + отчёт';
  }
  severityLabel(s: RubricSeverity): string {
    return s === 'high' ? 'Критично' : s === 'medium' ? 'Важно' : 'Замечание';
  }

  // ── Helpers ────────────────────────────────────────────────────────────────
  private markDirty(): void {
    this.isDirty.set(true);
    this.saveSuccess.set(false);
  }

  private nextManualCriterionId(): string {
    const existing = new Set(this.criteria().map(c => c.criterionId));
    let i = 1;
    while (existing.has(`REQ-${i}`)) i++;
    return `REQ-${i}`;
  }

  private nextManualPatternId(): string {
    const existing = new Set(this.forbidden().map(p => p.patternId));
    let i = 1;
    while (existing.has(`BAD-${i}`)) i++;
    return `BAD-${i}`;
  }

  private uid(prefix: string, n: number): string {
    return `${prefix}-${n}-${Math.random().toString(36).slice(2, 8)}`;
  }

  trackByUiId = (_: number, item: { uiId: string }) => item.uiId;
  trackByIndex = (i: number) => i;
}
