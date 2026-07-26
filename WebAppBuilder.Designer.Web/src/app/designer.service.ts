import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { config } from './../config';
import { ViewModelDescriptor } from './viewModelDescriptor';

@Injectable({ providedIn: 'root' })
export class DesignerService {
  constructor(
    private http: HttpClient
  ) {
  }

  getProjects(): Observable<Project[]> {
    return this.http.get<Project[]>(`${config.apiUrl}/Projects`);
  }

  getViewModels(projectId: number): Observable<string[]> {
    return this.http.get<string[]>(`${config.apiUrl}/ViewModels/${projectId}`);
  }

  getViewModel(projectId: number, name: String): Observable<ViewModelDescriptor> {
    return this.http.get<ViewModelDescriptor>(`${config.apiUrl}/ViewModel/${projectId}/${name}`);
  }

  saveViewModel(viewModel: ViewModelDescriptor) {
    return this.http.post(`${config.apiUrl}/ViewModel`, viewModel);
  }
}

export class Project {
  id!: number;
  name!: string;
}
