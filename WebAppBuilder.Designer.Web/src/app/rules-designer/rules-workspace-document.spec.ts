import { createRulesWorkspaceDocument, parseRulesWorkspaceDocument, rulesWorkspaceDocumentVersion } from './rules-workspace-document';

describe('rules workspace document', () => {
  it('round-trips a versioned draft', () => {
    const document = createRulesWorkspaceDocument(12, 'OrderViewModel', { blocks: { languageVersion: 0, blocks: [{ type: 'ruler_rules' }] } });
    expect(parseRulesWorkspaceDocument(JSON.stringify(document))).toEqual(document);
  });
  it('rejects unsupported versions before touching a workspace', () => {
    expect(() => parseRulesWorkspaceDocument(JSON.stringify({ version: rulesWorkspaceDocumentVersion + 1 }))).toThrowError(/Unsupported/);
  });
  it('rejects invalid identity', () => {
    expect(() => parseRulesWorkspaceDocument(JSON.stringify({ version: 2, projectId: '12', viewModelName: 'Test', workspace: {} }))).toThrowError(/incomplete/);
  });
});
