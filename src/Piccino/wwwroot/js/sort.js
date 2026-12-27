export function sortable(container, selector, { stepOf, getSave, onCancel }) {
  let dragged = null;
  let saveTimer;
  const items = () => [...container.querySelectorAll(selector)];
  const ids = () => items().map(item => Number(item.dataset.id));

  container.addEventListener('dragstart', event => {
    dragged = event.target.closest(selector);
    dragged?.classList.add('dragged');
  });

  container.addEventListener('dragover', event => {
    if (!dragged) {
      return;
    }
    event.preventDefault();
    const item = event.target.closest(selector);
    if (item && item !== dragged) {
      const all = items();
      item[all.indexOf(dragged) < all.indexOf(item) ? 'after' : 'before'](dragged);
    }
  });

  container.addEventListener('drop', event => {
    if (dragged) {
      event.preventDefault();
      dragged = null;
      getSave()(ids());
    }
  });

  container.addEventListener('dragend', () => {
    if (dragged) {
      dragged = null;
      onCancel();
    }
  });

  container.addEventListener('keydown', event => {
    const step = stepOf(event);
    if (!step) {
      return;
    }
    event.preventDefault();
    const all = items();
    const item = event.target.closest(selector);
    const position = all.indexOf(item) + step;
    if (!all[position]) {
      return;
    }

    all[position][step > 0 ? 'after' : 'before'](item);
    event.target.focus();
    const save = getSave();
    const order = ids();
    clearTimeout(saveTimer);
    saveTimer = setTimeout(() => save(order, `Moved to position ${position + 1}`), 400);
  });
}
