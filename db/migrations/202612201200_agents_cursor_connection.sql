-- Cursor cloud agent connections (SHIP-2552). A cursor-cloud row keeps its settings in cursor (jsonb) and the Cursor API key
-- encrypted (ASP.NET Data Protection, purpose of its own) with its last four characters beside it. It still fills receiver_url
-- (the API origin) and the signing secret and callback token columns, which are generated and unused, so the NOT NULLs hold.
ALTER TABLE agent_connection DROP CONSTRAINT agent_connection_type_check;
ALTER TABLE agent_connection ADD CONSTRAINT agent_connection_type_check CHECK (type IN ('linear-compatible', 'cursor-cloud'));
ALTER TABLE agent_connection ADD COLUMN cursor jsonb;
ALTER TABLE agent_connection ADD COLUMN api_key_protected text;
ALTER TABLE agent_connection ADD COLUMN api_key_last4 text;
