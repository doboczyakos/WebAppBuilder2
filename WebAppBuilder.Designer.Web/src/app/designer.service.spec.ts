import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { DesignerService, Project } from './designer.service';
import { config } from './../config';
import { ViewModelDescriptor } from './viewModelDescriptor';

describe('DesignerService', () => {
  let service: DesignerService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [DesignerService]
    });

    service = TestBed.inject(DesignerService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should fetch projects', () => {
    const mockProjects: Project[] = [
      { id: 1, name: 'Project A' },
      { id: 2, name: 'Project B' }
    ];

    service.getProjects().subscribe((projects) => {
      expect(projects.length).toBe(2);
      expect(projects).toEqual(mockProjects);
    });

    const req = httpMock.expectOne(`${config.apiUrl}/Projects`);
    expect(req.request.method).toBe('GET');
    req.flush(mockProjects);
  });

  it('should fetch view models by project ID', () => {
    const projectId = 1;
    const mockViewModels: string[] = ['ViewModel1', 'ViewModel2'];

    service.getViewModels(projectId).subscribe((viewModels) => {
      expect(viewModels.length).toBe(2);
      expect(viewModels).toEqual(mockViewModels);
    });

    const req = httpMock.expectOne(`${config.apiUrl}/ViewModels/${projectId}`);
    expect(req.request.method).toBe('GET');
    req.flush(mockViewModels);
  });

  it('should fetch a single view model by project ID and name', () => {
    const projectId = 1;
    const name = 'TestViewModel';
    const mockViewModel: ViewModelDescriptor = {
      projectId,
      name,
      title: "",
      fields: [],
      operations: []
    };

    service.getViewModel(projectId, name).subscribe((viewModel) => {
      expect(viewModel).toEqual(mockViewModel);
    });

    const req = httpMock.expectOne(`${config.apiUrl}/ViewModel/${projectId}/${name}`);
    expect(req.request.method).toBe('GET');
    req.flush(mockViewModel);
  });

  it('should save a view model', () => {
    const mockViewModel: ViewModelDescriptor = {
      projectId: 1,
      name: 'NewViewModel',
      title: "",
      fields: [],
      operations: []
    };

    service.saveViewModel(mockViewModel).subscribe((response) => {
      expect(response).toBeTruthy();
    });

    const req = httpMock.expectOne(`${config.apiUrl}/ViewModel`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(mockViewModel);
    req.flush({ success: true });
  });
});
