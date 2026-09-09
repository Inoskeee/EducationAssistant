import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AbstractControl, FormBuilder, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { QuillModule } from 'ngx-quill';
import { InternalApiService } from '../../core/internal-api.service';
import { StreamWithGroupsDto, TeacherLabWorkDto } from '../../core/api.types';

const ALLOWED_FILE_TYPES = new Set([
  'application/pdf',
  'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
]);
const MAX_FILE_MB = 10;

@Component({
  standalone: true,
  selector: 'ea-teacher-lab-create',
  imports: [CommonModule, ReactiveFormsModule, QuillModule],
  templateUrl: './teacher-lab-create.component.html',
  styleUrl: './teacher-lab-create.component.scss',
})
export class TeacherLabCreateComponent implements OnInit {
  private readonly api = inject(InternalApiService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);

  // ── Edit mode ──
  editLabId = signal<number | null>(null);
  editLab = signal<TeacherLabWorkDto | null>(null);
  loadingLab = signal(false);

  get isEditMode(): boolean { return this.editLabId() !== null; }
  get pageTitle(): string { return this.isEditMode ? `Редактирование: ${this.editLab()?.title ?? '…'}` : 'Новая лабораторная работа'; }
  get submitLabel(): string { return this.isEditMode ? 'Сохранить изменения' : 'Создать лабораторную'; }
  get submittingLabel(): string { return this.isEditMode ? 'Сохранение…' : 'Создание…'; }

  // ── Streams ──
  streams = signal<StreamWithGroupsDto[]>([]);
  streamsLoading = signal(false);

  // ── File ──
  selectedFile = signal<File | null>(null);
  fileError = signal<string | null>(null);

  // ── Submit ──
  isSubmitting = signal(false);
  submitError = signal<string | null>(null);
  submitSuccess = signal(false);

  readonly quillModules = {
    toolbar: [
      [{ header: [1, 2, 3, false] }],
      ['bold', 'italic', 'underline'],
      [{ color: [] }],
      [{ list: 'ordered' }, { list: 'bullet' }],
      ['link'],
      ['clean'],
    ],
  };

  form: FormGroup = this.fb.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    description: [''],
    streamId: [null, Validators.required],
    maxAttempts: [3, [Validators.required, Validators.min(1), Validators.max(20)]],
    deadlineUtc: [null],
    evaluationPrompt: ['', Validators.maxLength(4000)],
    codeEnabled: [false],
    reportEnabled: [true],
  }, { validators: this.componentValidator });

  ngOnInit(): void {
    this.loadStreams();

    const idParam = this.route.snapshot.paramMap.get('id');
    if (idParam) {
      const labId = parseInt(idParam, 10);
      this.editLabId.set(labId);
      this.loadLabForEdit(labId);
    }
  }

  private loadStreams(): void {
    this.streamsLoading.set(true);
    this.api.getStreams().subscribe({
      next: (streams) => {
        this.streams.set(streams.filter(s => s.isActive));
        this.streamsLoading.set(false);
      },
      error: () => this.streamsLoading.set(false),
    });
  }

  private loadLabForEdit(labId: number): void {
    this.loadingLab.set(true);
    this.api.getTeacherLabDetail(labId).subscribe({
      next: (lab) => {
        this.editLab.set(lab);
        this.prefillForm(lab);
        this.loadingLab.set(false);
      },
      error: () => {
        this.submitError.set('Не удалось загрузить данные лабораторной');
        this.loadingLab.set(false);
      },
    });
  }

  private prefillForm(lab: TeacherLabWorkDto): void {
    const streamId = lab.assignedStreams[0]?.streamId ?? null;
    const deadline = lab.deadlineUtc ? this.isoToDatetimeLocal(lab.deadlineUtc) : null;

    this.form.patchValue({
      title: lab.title,
      description: lab.description ?? '',
      streamId,
      maxAttempts: lab.defaultMaxAttempts,
      deadlineUtc: deadline,
      evaluationPrompt: lab.evaluationPrompt ?? '',
      codeEnabled: lab.codeEnabled ?? true,
      reportEnabled: lab.reportEnabled ?? true,
    });
  }

  componentValidator(group: AbstractControl): ValidationErrors | null {
    const code = group.get('codeEnabled')?.value;
    const report = group.get('reportEnabled')?.value;
    return code || report ? null : { componentRequired: true };
  }

  get componentError(): boolean {
    return !!this.form.errors?.['componentRequired'] && this.form.touched;
  }

  /** Convert ISO datetime string to value usable in <input type="datetime-local"> */
  private isoToDatetimeLocal(iso: string): string {
    const d = new Date(iso);
    const pad = (n: number) => n.toString().padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
  }

  // ── File handling ──

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) this.setFile(file);
    input.value = '';
  }

  onDragOver(event: DragEvent): void { event.preventDefault(); }

  onDrop(event: DragEvent): void {
    event.preventDefault();
    const file = event.dataTransfer?.files[0];
    if (file) this.setFile(file);
  }

  private setFile(file: File): void {
    this.fileError.set(null);
    if (!ALLOWED_FILE_TYPES.has(file.type)) {
      this.fileError.set('Поддерживаются только PDF и DOCX');
      return;
    }
    if (file.size > MAX_FILE_MB * 1024 * 1024) {
      this.fileError.set(`Максимальный размер файла — ${MAX_FILE_MB} МБ`);
      return;
    }
    this.selectedFile.set(file);
  }

  clearFile(): void {
    this.selectedFile.set(null);
    this.fileError.set(null);
  }

  fileSizeLabel(file: File): string {
    const kb = file.size / 1024;
    return kb < 1024 ? `${kb.toFixed(0)} КБ` : `${(kb / 1024).toFixed(1)} МБ`;
  }

  fileTypeLabel(file: File): string {
    return file.type.includes('pdf') ? 'PDF' : 'DOCX';
  }

  // ── Submit ──

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    // In create mode, file is required
    if (!this.isEditMode && !this.selectedFile()) {
      this.fileError.set('Файл задания обязателен');
      return;
    }

    this.isSubmitting.set(true);
    this.submitError.set(null);

    const v = this.form.value;
    const deadlineIso = v.deadlineUtc ? new Date(v.deadlineUtc).toISOString() : null;

    if (this.isEditMode) {
      this.api.updateLab(
        this.editLabId()!,
        v.title.trim(),
        v.description ?? '',
        v.streamId,
        v.maxAttempts,
        deadlineIso,
        this.selectedFile(),
        v.evaluationPrompt || null,
        v.codeEnabled ?? true,
        v.reportEnabled ?? true,
      ).subscribe({
        next: () => {
          this.isSubmitting.set(false);
          this.submitSuccess.set(true);
          setTimeout(() => void this.router.navigateByUrl('/labs'), 1200);
        },
        error: (err) => {
          this.isSubmitting.set(false);
          const reason = err?.error?.reason;
          this.submitError.set(this.mapError(reason) ?? 'Ошибка при сохранении');
        },
      });
    } else {
      this.api.createLab(
        v.title.trim(),
        v.description ?? '',
        v.streamId,
        v.maxAttempts,
        deadlineIso,
        this.selectedFile()!,
        v.evaluationPrompt || null,
        v.codeEnabled ?? true,
        v.reportEnabled ?? true,
      ).subscribe({
        next: (res) => {
          this.isSubmitting.set(false);
          if (res.ok) {
            this.submitSuccess.set(true);
            setTimeout(() => void this.router.navigateByUrl('/labs'), 1500);
          } else {
            this.submitError.set(this.mapError(res.reason));
          }
        },
        error: (err) => {
          this.isSubmitting.set(false);
          this.submitError.set(this.mapError(err?.error?.reason) ?? 'Ошибка при создании лабораторной');
        },
      });
    }
  }

  cancel(): void {
    void this.router.navigateByUrl('/labs');
  }

  openRubric(): void {
    const id = this.editLabId();
    if (id !== null) void this.router.navigate(['/labs', id, 'rubric']);
  }

  get titleCtrl() { return this.form.get('title')!; }
  get streamCtrl() { return this.form.get('streamId')!; }
  get maxAttemptsCtrl() { return this.form.get('maxAttempts')!; }
  get evaluationPromptCtrl() { return this.form.get('evaluationPrompt')!; }

  private mapError(reason: string | null | undefined): string {
    switch (reason) {
      case 'title_required': return 'Введите название лабораторной';
      case 'assignment_file_required': return 'Файл задания обязателен';
      case 'assignment_file_too_large': return 'Файл задания слишком большой (макс. 10 МБ)';
      case 'stream_not_found': return 'Выбранный поток не найден';
      case 'not_found': return 'Лабораторная не найдена';
      case 'invalid_max_attempts': return 'Недопустимое количество попыток';
      case 'component_config_invalid': return 'Выберите хотя бы один компонент (Код или Отчёт)';
      default: return reason ?? 'Неизвестная ошибка';
    }
  }
}
