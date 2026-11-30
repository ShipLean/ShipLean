import { useState } from 'react';
import { ToastHost } from '../../../components/ToastHost';
import { DraftContext } from '../../workItem/form/DraftContext';
import type { DraftLink } from '../../workItem/form/draft';
import { LinksEditor } from '../../workItem/links/LinksEditor';
import { AttachmentsSection } from '../../workItem/side/AttachmentsSection';
import { project } from '../../workItem/ct/WorkItemFormHarness';

// The two work item components the meeting page reuses, mounted for a meeting key as the page will: the Links editor
// inside a draft (its owner: the meeting page's links panel) and the Attachments section on its own.
export function MeetingReuseHarness({
  itemKey,
  initialLinks,
}: {
  itemKey: string;
  initialLinks: DraftLink[];
}) {
  const [links, setLinks] = useState(initialLinks);
  return (
    <DraftContext.Provider value={{ links, changed: false, setLinks }}>
      <LinksEditor project={project} itemKey={itemKey} />
      <AttachmentsSection project={project} itemKey={itemKey} />
      <ToastHost />
    </DraftContext.Provider>
  );
}
