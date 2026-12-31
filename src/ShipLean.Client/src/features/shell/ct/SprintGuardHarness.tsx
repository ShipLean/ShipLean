import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Route, Routes, useLocation } from 'react-router-dom';
import { projectsKey } from '../../../queries/shared';
import { ItemPeekContext } from '../../itemPeek/ItemPeekContext';
import { UnsavedGuardHost } from '../../workItem/form/UnsavedGuardHost';
import { useUnsavedGuard } from '../../workItem/form/useUnsavedGuard';
import { SprintScreensOnly } from '../SprintScreensOnly';
import { useProjects } from '../useShellQueries';
import { shellHarnessIds as ids } from './harnessIds';

// A form under the app's own unsaved-changes guard, as the work item form is.
function Form() {
  const [text, setText] = useState('saved');
  const [saved, setSaved] = useState('saved');
  useUnsavedGuard(text !== saved);
  return (
    <div>
      <input data-testid={ids.input} value={text} onChange={(e) => setText(e.target.value)} />
      <button type="button" data-testid={ids.save} onClick={() => setSaved(text)}>
        Save
      </button>
      <button type="button" data-testid={ids.discard} onClick={() => setText(saved)}>
        Discard
      </button>
    </div>
  );
}

// A sprint screen with one form, on the page or in the modal over it.
function SprintScreen({ modal }: { modal: boolean }) {
  const [open, setOpen] = useState(true);
  return (
    <div data-testid={ids.page}>
      <UnsavedGuardHost />
      <ItemPeekContext.Provider value={modal}>{open ? <Form /> : null}</ItemPeekContext.Provider>
      <button type="button" data-testid={ids.removeForm} onClick={() => setOpen(false)}>
        Remove form
      </button>
    </div>
  );
}

function TaskBoards() {
  const { pathname, search } = useLocation();
  return <span data-testid={ids.location}>{pathname + search}</span>;
}

// Outside the guard: what the project list says, and a button that reads it again, as a projectChanged event does.
function Setting() {
  const client = useQueryClient();
  const on = useProjects().data?.[0]?.sprintsEnabled;
  return (
    <>
      <span data-testid={ids.setting}>{String(on)}</span>
      <button
        type="button"
        data-testid={ids.reload}
        onClick={() => void client.invalidateQueries({ queryKey: projectsKey })}
      >
        Reload projects
      </button>
    </>
  );
}

// `outsideForm` is a form that is not on a sprint screen, so it says nothing about one.
export function SprintGuardHarness({
  modal = false,
  outsideForm = false,
}: {
  modal?: boolean;
  outsideForm?: boolean;
}) {
  return (
    <>
      <Setting />
      {outsideForm ? <Form /> : null}
      <Routes>
        <Route element={<SprintScreensOnly />}>
          <Route path="/p/:key/sprints" element={<SprintScreen modal={modal} />} />
        </Route>
        <Route path="/p/:key/task-boards" element={<TaskBoards />} />
      </Routes>
    </>
  );
}
