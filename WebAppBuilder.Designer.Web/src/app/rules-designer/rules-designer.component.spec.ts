import { Dialog, DialogRef } from '@angular/cdk/dialog';
import { NgZone, SimpleChange } from '@angular/core';
import { of, Subject } from 'rxjs';
import { DesignerService, RulesDocument, SaveRulesResult } from '../designer.service';
import { RulesDesignerComponent } from './rules-designer.component';
import { createRulesWorkspaceDocument } from './rules-workspace-document';
import { rulesFixture } from './testing/rules-fixture';

describe('RulesDesignerComponent request/discard lifecycle', () => {
  let service: jasmine.SpyObj<DesignerService>;
  let dialog: jasmine.SpyObj<Dialog>;
  let component: RulesDesignerComponent;
  const draft = JSON.stringify(createRulesWorkspaceDocument(1, 'TestModel', { blocks: { languageVersion: 0, blocks: [{ type: 'ruler_rules' }] } }));
  beforeEach(() => {
    service = jasmine.createSpyObj('DesignerService', ['getRules', 'saveRules']);
    dialog = jasmine.createSpyObj('Dialog', ['open']);
    component = new RulesDesignerComponent(service, new NgZone({ enableLongStackTrace: false }), dialog);
  });
  afterEach(() => component.ngOnDestroy());
  function answer(result: true | null): void {
    dialog.open.and.returnValue({ closed: of(result) } as unknown as DialogRef);
  }
  function select(projectId: number, viewModelName: string): void {
    component.projectId = projectId;
    component.viewModelName = viewModelName;
    component.ngOnChanges({ viewModelName: new SimpleChange(undefined, viewModelName, false) });
  }
  function emptyDocument(): RulesDocument {
    return {
      ...rulesFixture,
      revision: '0'.repeat(64),
      hasCustomRules: false,
      program: {
        statements: []
      }
    };
  }
  it('cancels the previous rules request when the ViewModel changes', () => {
    const first = new Subject<RulesDocument>();
    const second = new Subject<RulesDocument>();
    service.getRules.and.returnValues(first, second);
    select(1, 'OldModel');
    select(1, 'NewModel');
    expect(first.observed).toBeFalse();
    expect(second.observed).toBeTrue();
  });
  it('does not install old ViewModel metadata after switching', () => {
    const metadata = new Subject<RulesDocument>();
    const other = new Subject<RulesDocument>();
    service.getRules.and.returnValues(metadata, other);
    select(1, 'TestModel');
    select(2, 'TestModel');
    metadata.next(emptyDocument());
    expect(component.selectedViewModel).toBeUndefined();
    expect(metadata.observed).toBeFalse();
  });
  it('asks before reloading over unsaved changes when the ViewModel was saved', () => {
    service.getRules.and.returnValue(new Subject<RulesDocument>());
    component.hasChanges = true;
    answer(null);
    component.reloadToken = 1;
    component.ngOnChanges({ reloadToken: new SimpleChange(0, 1, false) });
    expect(dialog.open).toHaveBeenCalled();
    expect(service.getRules).not.toHaveBeenCalled();
  });
  it('reloads over unsaved changes after the reload is confirmed', () => {
    service.getRules.and.returnValue(new Subject<RulesDocument>());
    component.hasChanges = true;
    answer(true);
    component.reloadToken = 1;
    component.ngOnChanges({ reloadToken: new SimpleChange(0, 1, false) });
    expect(service.getRules).toHaveBeenCalled();
  });
  it('keeps the draft and revision after a failed Save', () => {
    const request = new Subject<SaveRulesResult>();
    service.saveRules.and.returnValue(request);
    component.projectId = 1;
    component.viewModelName = 'TestModel';
    component.selectedViewModel = rulesFixture;
    Reflect.set(component, 'rulesProgram', {
      statements: []
    });
    component.rulesRevision = 'old';
    component.workspaceJson = draft;
    component.hasChanges = true;
    component.save();
    expect(component.isSaving).toBeTrue();
    request.error({ error: { message: 'Compiler rejected source' } });
    expect(component.isSaving).toBeFalse();
    expect(component.hasChanges).toBeTrue();
    expect(component.workspaceJson).toBe(draft);
    expect(component.rulesRevision).toBe('old');
  });
  it('retains the new revision after a commit whose push failed', () => {
    const request = new Subject<SaveRulesResult>();
    service.saveRules.and.returnValue(request);
    component.projectId = 1;
    component.viewModelName = 'TestModel';
    component.selectedViewModel = rulesFixture;
    Reflect.set(component, 'rulesProgram', {
      statements: []
    });
    component.rulesRevision = 'old';
    component.workspaceJson = draft;
    component.hasChanges = true;
    component.save();
    request.next({
      revision: 'new',
      commitId: 'abc',
      pushed: false,
      warning: 'Push failed'
    });
    expect(component.rulesRevision).toBe('new');
    expect(component.hasChanges).toBeTrue();
    expect(component.canSave).toBeTrue();
  });
  it('sends only the neutral rules program, never editor state or generated source', () => {
    const request = new Subject<SaveRulesResult>();
    service.saveRules.and.returnValue(request);
    component.projectId = 1;
    component.viewModelName = 'TestModel';
    component.selectedViewModel = rulesFixture;
    component.rulesRevision = 'revision';
    component.workspaceJson = draft;
    Reflect.set(component, 'rulesProgram', {
      statements: []
    });
    component.save();
    expect(service.saveRules).toHaveBeenCalledWith({
      projectId: 1,
      name: 'TestModel',
      program: {
        statements: []
      },
      expectedRevision: 'revision'
    });
  });
  it('does not create an empty model after a rules load error', () => {
    const request = new Subject<RulesDocument>();
    service.getRules.and.returnValue(request);
    select(1, 'TestModel');
    request.error({ error: { message: 'Unsupported C#' } });
    expect(component.selectedViewModel).toBeUndefined();
    expect(component.canSave).toBeFalse();
  });
  it('blocks navigation while a Save request is in flight', () => {
    component.isSaving = true;
    let canLeave: boolean | undefined;
    component.canDeactivate().subscribe(value => canLeave = value);
    expect(canLeave).toBeFalse();
    expect(dialog.open).not.toHaveBeenCalled();
  });
  it('unsubscribes outstanding requests when destroyed', () => {
    const request = new Subject<RulesDocument>();
    service.getRules.and.returnValue(request);
    select(1, 'TestModel');
    component.ngOnDestroy();
    expect(request.observed).toBeFalse();
  });
});
