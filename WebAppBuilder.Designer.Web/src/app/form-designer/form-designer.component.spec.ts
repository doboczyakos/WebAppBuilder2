import { TestBed, ComponentFixture } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { FormDesignerComponent } from './form-designer.component';
import { DesignerService, Project } from '../designer.service';
import { FormsModule } from '@angular/forms';
import { PromptComponent } from '../prompt/prompt.component';

describe('FormDesignerComponent', () => {
  let component: FormDesignerComponent;
  let fixture: ComponentFixture<FormDesignerComponent>;
  let mockDesignerService: jasmine.SpyObj<DesignerService>;
  const mockProjects =  [{ id: 1, name: 'Project A' } as Project, { id: 2, name: 'Project B' } as Project];
  const mockViewModels = ['ViewModel1', 'ViewModel2'];

  beforeEach(async () => {
    mockDesignerService = jasmine.createSpyObj('DesignerService', ['getProjects', 'getViewModels', 'getViewModel', 'saveViewModel', 'getRuleReferences']);
    mockDesignerService.getProjects.and.returnValue(of(mockProjects));
    mockDesignerService.getViewModels.and.returnValue(of(mockViewModels));

    await TestBed.configureTestingModule({
      imports: [FormsModule, FormDesignerComponent],
      providers: [
        { provide: DesignerService, useValue: mockDesignerService }
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(FormDesignerComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should fetch projects on initialization', () => {
    component.ngOnInit();
    fixture.detectChanges();

    expect(mockDesignerService.getProjects).toHaveBeenCalled();
    expect(component.projects).toEqual(mockProjects);
  });

  it('should select a project and fetch its ViewModels', () => { 
    component.projects = [{ id: 1, name: 'Project A' }];
    component.projectSelected(1);

    expect(mockDesignerService.getViewModels).toHaveBeenCalledWith(1);
    expect(component.viewModels).toEqual(mockViewModels);
    expect(component.selectedProject?.id).toBe(1);
  });

  it('should handle error during project selection', () => {
    spyOn(console, 'error');
    mockDesignerService.getViewModels.and.returnValue(throwError(() => new Error('Error fetching ViewModels')));

    component.projects = [{ id: 1, name: 'Project' }];
    component.projectSelected(1);

    expect(component.isInErrorState).toBeTrue();
    expect(console.error).toHaveBeenCalled();
    expect(component.viewModels).toBeUndefined();
  });

  it('should add a new ViewModel with a unique name', () => {
    component.viewModels = ['ExistingViewModel'];
    component.selectedProject = { id: 1, name: 'Project' };

    const dialogRef = component.addNewViewModel();
    (dialogRef?.componentInstance as PromptComponent).value = 'NewViewModel';
    (dialogRef?.componentInstance as PromptComponent).okClicked();    

    expect(component.viewModels).toContain('NewViewModel');
  });

  it('should not add a new ViewModel if name is not unique', () => {
    component.viewModels = ['ExistingViewModel'];
    component.selectedProject = { id: 1, name: 'Project' };

    const dialogRef = component.addNewViewModel();
    (dialogRef?.componentInstance as PromptComponent).value = 'ExistingViewModel';
    (dialogRef?.componentInstance as PromptComponent).okClicked();

    expect(component.viewModels).toEqual( ['ExistingViewModel']);
  });

  it('should detect changes in the selected ViewModel', () => {
    const mockViewModel = { projectId: 1, name: 'ViewModel1', title: '', fields: [], operations: [] };
    component.selectedViewModel = { ...mockViewModel };
    (component as any).savedViewModelSnapshot = JSON.stringify(mockViewModel);

    component.selectedViewModel.fields.push({} as any);
    expect(component.hasViewModelChanges()).toBe(true);

    (component as any).savedViewModelSnapshot = JSON.stringify(component.selectedViewModel);
    expect(component.hasViewModelChanges()).toBe(false);
  });

  it('should save the ViewModel when forms are valid', () => {
    const mockViewModel = { projectId: 1, name: 'ViewModel1', title: '', fields: [], operations: [] };
    component.selectedViewModel = mockViewModel;

    mockDesignerService.saveViewModel.and.returnValue(of(mockViewModel));

    spyOn(component, 'isSelectedFieldFormValid').and.returnValue(true);
    spyOn(component, 'isSelectedFormOperationFormValid').and.returnValue(true);

    component.saveViewModel();

    expect(mockDesignerService.saveViewModel).toHaveBeenCalledWith(mockViewModel);
  });

  it('should reload the rule references after saving only the rules', () => {
    const mockViewModel = { projectId: 1, name: 'ViewModel1', title: '', fields: [], operations: [] };
    const saved = new Subject<void>();
    component.selectedProject = { id: 1, name: 'Project' };
    component.selectedViewModel = mockViewModel;
    (component as any).savedViewModelSnapshot = JSON.stringify(mockViewModel);
    component.rulesDesigner = { canDeactivate: () => of(true), hasChanges: true, canSave: true, save: () => saved };

    mockDesignerService.getRuleReferences.and.returnValue(of(['ViewModel1.Name']));

    spyOn(component, 'isSelectedFieldFormValid').and.returnValue(true);
    spyOn(component, 'isSelectedFormOperationFormValid').and.returnValue(true);

    component.saveViewModel();

    expect(mockDesignerService.getRuleReferences).not.toHaveBeenCalled();

    saved.next();

    expect(mockDesignerService.getRuleReferences).toHaveBeenCalledWith(1, 'ViewModel1');
    expect(component.ruleReferences).toEqual(['ViewModel1.Name']);
  });
});
