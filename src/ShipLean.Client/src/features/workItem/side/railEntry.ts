// The History rail's entry look, shared with the ask lines (decisions.html .rev): on a desktop the badge sits in a 30px
// gutter and a 1px line joins it to the next entry's badge, stopping at the list's last entry. Touch keeps its grid.
export const railEntryClass = {
  desktop:
    "relative pb-3 pl-[30px] last:pb-0 before:absolute before:top-5.5 before:bottom-0.5 before:left-2.5 before:w-px before:bg-edge before:content-[''] last:before:hidden",
  touch: 'grid grid-cols-[22px_minmax(0,1fr)] gap-2 pb-3 last:pb-0',
};
