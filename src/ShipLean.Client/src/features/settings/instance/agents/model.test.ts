import { expect, test } from 'vitest';
import dto from '../../../../../../ShipLean.TestSupport/DtoFixtures/agents/agent-connection-cursor.dto.json';
import put from '../../../../../../ShipLean.TestSupport/DtoFixtures/agents/agent-connection-cursor.put.json';
import { connectionTypes, type AgentConnectionDto, type AgentConnectionPut } from './model';

// The pinned fixtures the server round-trips are typed by the client model, so a field renamed on one side breaks here.
test('cursorDto_WhenFromFixture_ShouldParseAsAgentConnectionDto', () => {
  const parsed: AgentConnectionDto = dto.cursorCloud as AgentConnectionDto;
  expect(parsed.type).toBe(connectionTypes.cursorCloud);
  expect(parsed.apiKeyLast4).toBe('cdef');
  expect(parsed.cursor?.maxLiveSessionsPerProject).toBe(5);
  expect(parsed.cursor?.auth).toBe('serviceAccount');
  expect(Object.keys(parsed.cursor ?? {}).sort()).toEqual([
    'agentOrigin',
    'apiOrigin',
    'auth',
    'autoCreatePr',
    'defaultModel',
    'demoCapable',
    'maxLiveSessionsPerProject',
    'pool',
  ]);
});

test('linearDto_WhenFromFixture_ShouldHaveNoCursorFields', () => {
  const parsed: AgentConnectionDto = dto.linearCompatible as AgentConnectionDto;
  expect(parsed.type).toBe(connectionTypes.linearCompatible);
  expect(parsed.cursor).toBeNull();
  expect(parsed.apiKeyLast4).toBeNull();
});

test('cursorPut_WhenFromFixture_ShouldParseAsAgentConnectionPut', () => {
  const parsed: AgentConnectionPut = put.cursorCloud as AgentConnectionPut;
  expect(parsed.type).toBe(connectionTypes.cursorCloud);
  expect(parsed.apiKey).toBe('key_0123456789abcdef');
  expect((put.cursorCloudKeepKey as AgentConnectionPut).apiKey).toBeNull();
});
