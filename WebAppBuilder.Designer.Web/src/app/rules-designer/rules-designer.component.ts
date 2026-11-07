import { createRulesProgram, createBlocklyWorkspace } from './blockly/rules-program-adapter';
import { RulesProgram } from '../rules/rules-program';
import { CommonModule } from '@angular/common';
import { Component, ElementRef, HostListener, Input, NgZone, OnChanges, OnDestroy, SimpleChanges, ViewChild } from '@angular/core';
import { Dialog } from '@angular/cdk/dialog';
import { firstValueFrom, map, Observable, of, Subject, Subscription, throwError } from 'rxjs';
import * as Blockly from 'blockly/core';
import * as En from 'blockly/msg/en';
import { DesignerService } from '../designer.service';
import { PromptComponent } from '../prompt/prompt.component';
import { createInitialRulesWorkspace, createRulerToolbox, lockRulesRoots, registerRulerBlocks } from './blockly/ruler-blocks';
import { setRulesModel, setRulesResourceEditor, restoreRulesWorkspace } from './blockly/rules-context';
import { rulerConnectionChecker } from './blockly/ruler-connection-checker';
import { RulesDiagnostic, showRulesDiagnostics } from './blockly/rules-workspace-validator';
import { RulesSemantics } from './rules-semantics';
import { RulesModel, modelDiagnostics } from './rules-types';
import { createRulesWorkspaceDocument, parseRulesWorkspaceDocument, RulesWorkspaceDocument } from './rules-workspace-document';
Blockly.setLocale(En);
registerRulerBlocks();

export interface RulesResource { id: string; key: string; text: string; }

@Component({
  selector: 'app-rules-designer',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './rules-designer.component.html',
  styleUrl: './rules-designer.component.css'
})
export class RulesDesignerComponent implements OnChanges, OnDestroy {
  @Input({ required: true }) projectId!: number;
  @Input({ required: true }) viewModelName!: string;
  @Input() reloadToken = 0;
  public selectedViewModel?: RulesModel;
  public get modelWarnings(): string[] { return this.selectedViewModel ? modelDiagnostics(this.selectedViewModel) : []; }
  public diagnostics: RulesDiagnostic[] = [];
  public workspaceJson = '';
  public programJson = '';
  private rulesProgram?: RulesProgram;
  public rulesRevision = '';
  public hasCustomRules = false;
  public isSaving = false;
  public savedCommit?: string;
  private pendingWorkspace?: Record<string, unknown>;
  private saveRequest?: Subscription;
  public errorMessage?: string;
  public isLoading = false;
  public hasChanges = false;
  public resources: RulesResource[] = [];
  public showProgram = false;
  public showWorkspace = false;
  public selectedResourceId?: string;
  private workspace?: Blockly.WorkspaceSvg;
  private blocklyHost?: ElementRef<HTMLDivElement>;
  private resizeObserver?: ResizeObserver;
  private initialWorkspaceSnapshot = '';
  private refreshTimer?: number;
  private fitTimer?: number;
  private rulesRequest?: Subscription;
  private requestVersion = 0;
  private importVersion = 0;
  private destroyed = false;

  @ViewChild('resourcesList') private resourcesList?: ElementRef<HTMLDivElement>;

  @ViewChild('blocklyHost')
  set blocklyHostElement(value: ElementRef<HTMLDivElement> | undefined) {
    this.blocklyHost = value;
    this.initializeWorkspace();
  }

  constructor(private readonly designerService: DesignerService, private readonly ngZone: NgZone, private readonly dialog: Dialog) {
  }

  ngOnChanges(changes: SimpleChanges) {
    if (changes['projectId'] || changes['viewModelName']) {
      this.load();
      return;
    }
    if (changes['reloadToken'] && !changes['reloadToken'].firstChange) {
      const version = this.requestVersion;
      this.confirmReload().subscribe(confirmed => {
        if (confirmed && version === this.requestVersion && !this.destroyed)
          this.load();
      });
    }
  }

  ngOnDestroy() {
    this.destroyed = true;
    this.requestVersion++;
    this.importVersion++;
    this.rulesRequest?.unsubscribe();
    this.saveRequest?.unsubscribe();
    this.disposeWorkspace();
  }

  canDeactivate(): Observable<boolean> {
    return this.confirmWorkspaceDiscard();
  }

  @HostListener('window:beforeunload', ['$event'])
  beforeUnload(event: BeforeUnloadEvent) {
    this.refreshWorkspaceState();
    if (this.hasChanges || this.isSaving) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  public get canSave(): boolean {
    return !!this.selectedViewModel && !!this.rulesProgram && !!this.rulesRevision && !this.isLoading && !this.isSaving;
  }

  save(): Observable<void> {
    this.refreshWorkspaceState();
    if (!this.canSave)
      return throwError(() => new Error('The rules cannot be saved while they are invalid, loading or already being saved.'));
    try {
      parseRulesWorkspaceDocument(this.workspaceJson);
    } catch (error) {
      return throwError(() => error);
    }
    const version = this.requestVersion;
    const snapshot = this.workspaceJson;
    const done = new Subject<void>();
    this.isSaving = true;
    this.errorMessage = undefined;
    this.saveRequest = this.designerService.saveRules({
      projectId: this.projectId,
      name: this.viewModelName,
      program: this.rulesProgram!,
      expectedRevision: this.rulesRevision
    }).subscribe({
      next: result => {
        if (version !== this.requestVersion || this.destroyed)
          return;
        this.isSaving = false;
        this.rulesRevision = result.revision;
        this.savedCommit = result.commitId;
        if (result.pushed)
          this.initialWorkspaceSnapshot = snapshot;
        else
          this.errorMessage = result.warning ?? 'The local commit could not be pushed. Retry Save.';
        this.refreshWorkspaceState();
        done.next();
        done.complete();
      },
      error: error => {
        if (version !== this.requestVersion || this.destroyed)
          return;
        this.isSaving = false;
        this.errorMessage = error.error?.message ?? 'The rules could not be saved. Your draft is still in the editor.';
        done.error(error);
      }
    });
    return done.asObservable();
  }

  copyProgram() {
    this.refreshWorkspaceState();
    this.copy(this.programJson, 'Clipboard access is not available.', 'The rules model could not be copied.');
  }

  resetWorkspace() {
    const workspace = this.workspace;
    if (!workspace)
      return;
    this.confirmWorkspaceDiscard().subscribe(confirmed => {
      if (!confirmed || workspace !== this.workspace)
        return;
      this.importVersion++;
      Blockly.Events.disable();
      try {
        workspace.clear();
        createInitialRulesWorkspace(workspace);
        workspace.clearUndo();
      } finally {
        Blockly.Events.enable();
      }
      this.refreshWorkspaceState();
      this.scheduleFit();
    });
  }

  cleanUpWorkspace() {
    this.workspace?.cleanUp();
  }

  zoomToFit() {
    this.workspace?.zoomToFit();
  }

  copyJson() {
    this.refreshWorkspaceState();
    this.copy(this.workspaceJson, 'Clipboard access is not available in this browser.', 'The draft JSON could not be copied to the clipboard.');
  }

  private copy(text: string, unavailable: string, failed: string) {
    if (!text)
      return;
    if (!navigator.clipboard) {
      this.errorMessage = unavailable;
      return;
    }
    navigator.clipboard.writeText(text).catch(() => {
      if (!this.destroyed)
        this.errorMessage = failed;
    });
  }

  exportJson() {
    this.refreshWorkspaceState();
    if (!this.workspaceJson)
      return;
    const url = URL.createObjectURL(new Blob([this.workspaceJson], { type: 'application/json' }));
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = `${this.viewModelName}.rules.workspace.json`;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    window.setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  importJson(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || !this.workspace)
      return;
    const workspace = this.workspace;
    const version = ++this.importVersion;
    file.text().then(async json => {
      if (this.destroyed || version !== this.importVersion || workspace !== this.workspace)
        return;
      const document = parseRulesWorkspaceDocument(json);
      if (!await firstValueFrom(this.confirmWorkspaceDiscard()) || this.destroyed || version !== this.importVersion || workspace !== this.workspace)
        return;
      this.loadWorkspaceDocument(document);
    }).catch(error => {
      if (!this.destroyed && version === this.importVersion && workspace === this.workspace)
        this.errorMessage = error instanceof Error ? error.message : 'The workspace could not be imported.';
    });
  }

  focusDiagnostic(diagnostic: RulesDiagnostic) {
    if (diagnostic.blockId)
      this.focusBlock(diagnostic.blockId);
  }

  updateResourceText(id: string, text: string) {
    this.workspace?.getBlockById(id)?.setFieldValue(text, 'TEXT');
  }

  selectResource(resource: RulesResource) {
    this.focusBlock(resource.id);
  }

  focusResource(id: string) {
    const field = this.resourcesList?.nativeElement.querySelector<HTMLTextAreaElement>('textarea[data-id="' + CSS.escape(id) + '"]');
    field?.scrollIntoView({ block: 'nearest' });
    field?.focus();
  }

  private load() {
    const version = ++this.requestVersion;
    this.importVersion++;
    this.rulesRequest?.unsubscribe();
    this.disposeWorkspace();
    this.selectedViewModel = undefined;
    this.errorMessage = undefined;
    this.isLoading = true;
    this.rulesRequest = this.designerService.getRules(this.projectId, this.viewModelName).subscribe({
      next: document => {
        if (version !== this.requestVersion || this.destroyed)
          return;
        try {
          const { viewModel, runtimeTypes, externalDependencies } = document;
          const metadata: RulesModel = { viewModel, runtimeTypes, externalDependencies };
          this.pendingWorkspace = createBlocklyWorkspace(document.program, metadata);
          this.rulesRevision = document.revision;
          this.hasCustomRules = document.hasCustomRules;
          this.selectedViewModel = metadata;
          this.isLoading = false;
          this.initializeWorkspace();
        } catch (error) {
          this.selectedViewModel = undefined;
          this.isLoading = false;
          this.errorMessage = 'Rules could not be reconstructed: ' + (error instanceof Error ? error.message : String(error));
        }
      },
      error: error => {
        if (version === this.requestVersion && !this.destroyed) {
          this.errorMessage = error.error?.message ?? 'The model or rules could not be loaded. Existing rules have not been replaced.';
          this.isLoading = false;
        }
      }
    });
  }

  private initializeWorkspace() {
    if (!this.blocklyHost || !this.selectedViewModel || this.workspace || this.destroyed)
      return;
    this.blocklyHost.nativeElement.replaceChildren();
    try {
      this.ngZone.runOutsideAngular(() => {
        this.workspace = Blockly.inject(this.blocklyHost!.nativeElement, {
          toolbox: createRulerToolbox(),
          media: 'assets/blockly/',
          trashcan: true,
          sounds: false,
          plugins: { connectionChecker: rulerConnectionChecker },
          grid: { spacing: 20, length: 3, colour: '#d9d9d9', snap: true },
          zoom: { controls: true, wheel: true, startScale: 0.8, maxScale: 1.5, minScale: 0.4, scaleSpeed: 1.1 },
          move: { scrollbars: true, drag: true, wheel: true }
        });
        setRulesModel(this.workspace, this.selectedViewModel!);
        setRulesResourceEditor(this.workspace, { edit: block => this.ngZone.run(() => this.focusResource(block.id)) });
        Blockly.Events.disable();
        try {
          if (this.pendingWorkspace) {
            restoreRulesWorkspace(this.workspace, () => Blockly.serialization.workspaces.load(this.pendingWorkspace!, this.workspace!));
            lockRulesRoots(this.workspace);
            this.pendingWorkspace = undefined;
          } else {
            createInitialRulesWorkspace(this.workspace);
          }
          this.workspace.clearUndo();
        } finally {
          Blockly.Events.enable();
        }
        this.workspace.addChangeListener(event => this.workspaceChanged(event));
        if (typeof ResizeObserver !== 'undefined') {
          this.resizeObserver = new ResizeObserver(() => {
            if (this.workspace)
              Blockly.svgResize(this.workspace);
          });
          this.resizeObserver.observe(this.blocklyHost!.nativeElement);
        }
      });
    } catch (error) {
      this.disposeWorkspace();
      this.errorMessage = 'Blockly initialization failed: ' + (error instanceof Error ? error.message : String(error));
      return;
    }
    this.refreshWorkspaceState();
    this.initialWorkspaceSnapshot = this.workspaceJson;
    this.hasChanges = false;
    this.scheduleFit();
  }

  private confirmWorkspaceDiscard(): Observable<boolean> {
    return this.confirmDiscard('Discard changes', 'Discard the unsaved rules changes? Export JSON first to keep a draft backup.');
  }

  private confirmReload(): Observable<boolean> {
    return this.confirmDiscard('Reload rules', 'The ViewModel was saved. Reload the rules and discard the unsaved rules changes?');
  }

  private confirmDiscard(header: string, message: string): Observable<boolean> {
    this.refreshWorkspaceState();
    if (this.isSaving)
      return of(false);
    if (!this.hasChanges)
      return of(true);
    return this.dialog.open(PromptComponent, { data: { header, message } }).closed.pipe(map(result => result === true));
  }

  private disposeWorkspace() {
    if (this.refreshTimer !== undefined)
      window.clearTimeout(this.refreshTimer);
    if (this.fitTimer !== undefined)
      window.clearTimeout(this.fitTimer);
    this.refreshTimer = this.fitTimer = undefined;
    this.resizeObserver?.disconnect();
    this.resizeObserver = undefined;
    this.workspace?.dispose();
    this.workspace = undefined;
    this.workspaceJson = '';
    this.programJson = '';
    this.rulesProgram = undefined;
    this.rulesRevision = '';
    this.pendingWorkspace = undefined;
    this.savedCommit = undefined;
    this.hasCustomRules = false;
    this.diagnostics = [];
    this.initialWorkspaceSnapshot = '';
    this.hasChanges = false;
    this.resources = [];
    this.selectedResourceId = undefined;
  }

  private workspaceChanged(event: Blockly.Events.Abstract) {
    if (event.type === Blockly.Events.SELECTED) {
      this.ngZone.run(() => this.resourceSelected((event as Blockly.Events.Selected).newElementId));
      return;
    }
    if (event.isUiEvent)
      return;
    if (this.refreshTimer !== undefined)
      window.clearTimeout(this.refreshTimer);
    this.refreshTimer = window.setTimeout(() => {
      this.refreshTimer = undefined;
      if (!this.destroyed)
        this.ngZone.run(() => this.refreshWorkspaceState());
    }, 50);
  }

  private refreshWorkspaceState() {
    if (!this.workspace)
      return;
    lockRulesRoots(this.workspace);
    const state = Blockly.serialization.workspaces.save(this.workspace) as Record<string, unknown>;
    this.workspaceJson = JSON.stringify(createRulesWorkspaceDocument(this.projectId, this.viewModelName, state), null, 2);
    if (this.selectedViewModel) {
      const mapped = createRulesProgram(state, this.selectedViewModel);
      this.diagnostics = mapped.diagnostics;
      this.rulesProgram = mapped.program;
      this.programJson = mapped.program ? JSON.stringify(mapped.program, null, 2) : '';
      showRulesDiagnostics(this.workspace, this.diagnostics);
    }
    this.resources = this.usedResources();
    this.hasChanges = this.workspaceJson !== this.initialWorkspaceSnapshot;
  }

  private focusBlock(id: string) {
    const block = this.workspace?.getBlockById(id) as Blockly.BlockSvg | null | undefined;
    if (!block || !this.workspace)
      return;
    this.workspace.centerOnBlock(block.id);
    block.select();
  }

  private resourceSelected(blockId: string | null | undefined) {
    const block = blockId ? this.workspace?.getBlockById(blockId) : null;
    const resource = block?.type === 'ruler_resource' ? block : block?.getInputTargetBlock('MESSAGE') ?? block?.getInputTargetBlock('TEXT');
    this.selectedResourceId = resource?.type === 'ruler_resource' ? resource.id : undefined;
    const id = this.selectedResourceId;
    if (id)
      window.setTimeout(() => this.resourcesList?.nativeElement.querySelector('textarea[data-id="' + CSS.escape(id) + '"]')?.scrollIntoView({ block: 'nearest' }), 60);
  }

  private usedResources(): RulesResource[] {
    const root = this.workspace?.getBlocksByType('ruler_rules', false)[0];
    if (!root || !this.selectedViewModel)
      return [];
    const semantics = new RulesSemantics(this.selectedViewModel);
    return semantics.resources(root).map(block => ({ id: block.id, key: semantics.resourceKey(block) ?? '', text: String(block.getFieldValue('TEXT') ?? '') }));
  }

  private scheduleFit() {
    if (this.fitTimer !== undefined)
      window.clearTimeout(this.fitTimer);
    this.fitTimer = window.setTimeout(() => {
      this.fitTimer = undefined;
      if (this.workspace) {
        Blockly.svgResize(this.workspace);
        this.workspace.scrollCenter();
      }
    });
  }

  private loadWorkspaceDocument(document: RulesWorkspaceDocument) {
    if (!this.workspace)
      return;
    if (document.projectId !== this.projectId || document.viewModelName !== this.viewModelName)
      throw new Error(`The workspace belongs to ${document.viewModelName} in project ${document.projectId}, not to the selected ViewModel.`);
    const previous = Blockly.serialization.workspaces.save(this.workspace) as Record<string, unknown>;
    try {
      this.replaceWorkspaceState(document.workspace);
    } catch (error) {
      this.replaceWorkspaceState(previous);
      throw error;
    }
    this.workspace.clearUndo();
    this.errorMessage = undefined;
    this.refreshWorkspaceState();
    this.scheduleFit();
  }

  private replaceWorkspaceState(state: Record<string, unknown>) {
    const workspace = this.workspace;
    if (!workspace)
      return;
    Blockly.Events.disable();
    try {
      restoreRulesWorkspace(workspace, () => Blockly.serialization.workspaces.load(state, workspace));
      lockRulesRoots(workspace);
    } finally {
      Blockly.Events.enable();
    }
  }
}
