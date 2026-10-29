import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { config } from './../config';
import { ViewModelDescriptor } from './viewModelDescriptor';
import { RulesProgram } from './rules/rules-program';
import { RulesModel } from './rules-designer/rules-types';

@Injectable({ providedIn: 'root' })
export class DesignerService {
  constructor(private http: HttpClient) {
  }

  getProjects(): Observable<Project[]> {
    return this.http.get<Project[]>(`${config.apiUrl}/Projects`);
  }

  getViewModels(projectId: number): Observable<string[]> {
    return this.http.get<string[]>(`${config.apiUrl}/ViewModels/${projectId}`);
  }

  getViewModel(projectId: number, name: string): Observable<ViewModelDescriptor> {
    return this.http.get<ViewModelDescriptor>(`${config.apiUrl}/ViewModel/${projectId}/${name}`);
  }

  getRuleViewModels(projectId: number): Observable<string[]> {
    return this.http.get<string[]>(`${config.apiUrl}/Rules/ViewModels/${projectId}`);
  }

  getRuleReferences(projectId: number, name: string): Observable<string[]> {
    return this.http.get<string[]>(`${config.apiUrl}/Rules/References/${projectId}/${encodeURIComponent(name)}`);
  }

  getRules(projectId: number, name: string): Observable<RulesDocument> {
    return this.http.get<RulesDocument>(`${config.apiUrl}/Rules/${projectId}/${encodeURIComponent(name)}`);
  }

  saveRules(request: SaveRulesRequest): Observable<SaveRulesResult> {
    return this.http.post<SaveRulesResult>(`${config.apiUrl}/Rules`, request);
  }

  saveViewModel(viewModel: ViewModelDescriptor) {
    return this.http.post(`${config.apiUrl}/ViewModel`, viewModel);
  }
}

export class Project {
  id!: number;
  name!: string;
}

export interface RulesDocument extends RulesModel {
  revision: string;
  program: RulesProgram;
  hasCustomRules: boolean;
}

export interface SaveRulesRequest {
  projectId: number;
  name: string;
  program: RulesProgram;
  expectedRevision: string;
}

export interface SaveRulesResult {
  revision: string;
  commitId: string;
  pushed: boolean;
  warning?: string;
}
