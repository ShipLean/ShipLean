-- When the person last set their own display name on their profile. While it is set, sign-in (the proxy's name header, the
-- tidied email prefix) leaves the name alone, so a name the person chose is never overwritten by the identity provider.
ALTER TABLE app_user ADD COLUMN name_edited_at timestamptz;
