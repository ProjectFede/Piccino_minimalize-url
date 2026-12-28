import * as api from './api.js';
import { findMatches, hasProtocol, looksLikeAddress, matchByName, resultRow, sameAddress, searchRank, toAddress } from './command.js';
import { choice, element, icon, showError, showToast, tagDot } from './dom.js';
import { download, readBookmarks, toPng } from './files.js';
import { groupItems, groupPage, groupRow } from './groups.js';
import {
  checkNote, dayText, endNote, isPastExpiry, lastOpenedDate, linkDetail, linkRow, linksToReview, mostUsed, overview, pinnedLinks, quickLink, reviewRow, reviewSection
} from './links.js';
import { findProblem, readAddress, suggestedRow } from './missing.js';
import { navItem } from './sidebar.js';
import { sortable } from './sort.js';
import { colorPicker, linkCount, tagItems, tagRow, unusedColor } from './tags.js';

const byId = id => document.getElementById(id);
const command = byId('command');
const commandText = byId('command-text');
const commandCode = byId('command-code');
const commandTitle = byId('command-title');
const editDialog = byId('edit-dialog');
const editForm = byId('edit-form');
const tagsDialog = byId('tags-dialog');
const tagForm = byId('tag-form');
const groupsDialog = byId('groups-dialog');
const groupForm = byId('group-form');
const addDialog = byId('add-dialog');
const addForm = byId('add-form');
const importDialog = byId('import-dialog');
const importForm = byId('import-form');
const deleteDialog = byId('delete-dialog');
const qrDialog = byId('qr-dialog');
const qrImage = byId('qr-image');
const menu = byId('menu');
const detail = byId('detail');
const sidebar = byId('sidebar');

const lastExpiry = Number.MAX_SAFE_INTEGER;
const expiryOrder = link => {
  if (!link.isActive) {
    return lastExpiry;
  }
  return link.expiresAt ? Date.parse(link.expiresAt) : lastExpiry - 1;
};
const sorts = [
  { value: 'clicks', label: 'Most used', compare: (a, b) => b.clickCount - a.clickCount },
  { value: 'opened', label: 'Last opened', compare: (a, b) => lastOpenedDate(b).localeCompare(lastOpenedDate(a)) },
  { value: 'recent', label: 'Most recent', compare: (a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt) },
  { value: 'name', label: 'Name A-Z', compare: (a, b) => a.code.localeCompare(b.code, 'en') },
  { value: 'expiring', label: 'Expiring soon', compare: (a, b) => expiryOrder(a) - expiryOrder(b) }
];

let links = [];
let tags = [];
let groups = [];
let selectedId = null;
const checkedIds = new Set();
let isSelecting = false;
let section = 'all';
let search = '';
let isCreating = false;
let suggestionFor = '';
let cleanAddress = '';
let similar = { text: '', name: null };
let activeResult = 0;
let sort = sorts.find(item => item.value === localStorage.getItem('sort')) ?? sorts[0];
let createTagId = null;
let editTagId = null;
let editGroups = new Map();
let openLink = null;
let confirmAction = null;
let useNewTag = null;
let useNewGroup = null;
let addableLinks = [];
let bookmarks = [];
let canAddToDesktop = false;
let hotkey = null;
let pressedKeys = '';
let startup = { isSupported: false, isEnabled: false };
let automaticBackup = { isEnabled: false, last: null, folder: '' };
let menuButton = null;
let deletion = null;

const currentTag = () => tags.find(tag => section === `tag-${tag.id}`);
const currentGroup = () => groups.find(group => section === `group-${group.id}`);
const isInGroup = group => group.linkIds.includes(openLink?.id);
const isGroupChosen = group => editGroups.get(group.id) ?? isInGroup(group);

function visibleLinks() {
  const text = search.trim().toLowerCase();
  const tag = currentTag();
  return links
    .filter(link =>
      (!tag || link.tag?.id === tag.id)
      && [link.code, link.title, link.targetUrl].some(value => value.toLowerCase().includes(text)))
    .sort((a, b) => (text ? searchRank(a.code, text) - searchRank(b.code, text) : 0) || sort.compare(a, b));
}

function openSection(name) {
  section = name;
  search = '';
  stopSelecting();
  sidebar.hidePopover();
  render();
}

function renderSidebar() {
  const { broken, expired, unused } = linksToReview(links);
  const reviewCount = broken.length + expired.length + unused.length;
  const item = (key, label, count, options = {}) => navItem({
    key, label, count, current: section === key, onSelect: () => openSection(key), ...options
  });

  byId('nav-main').replaceChildren(
    item('all', 'All links', links.length),
    item('review', 'To review', reviewCount, { warning: reviewCount > 0 }));
  byId('open-settings').ariaCurrent = section === 'settings' ? 'page' : null;
  byId('nav-groups').replaceChildren(...groups.map(group =>
    item(`group-${group.id}`, `/${group.name}`, group.linkIds.length)));
  byId('nav-tags').replaceChildren(...tags.map(tag =>
    item(`tag-${tag.id}`, tag.name, tag.linkCount, { color: tag.color })));
}

function renderListHead(visible) {
  byId('list-title').textContent = search ? `Results for “${search}”` : currentTag()?.name ?? 'All links';
  byId('clear-search').hidden = !search;
  byId('list-count').textContent = linkCount(visible.length);
  byId('sort').replaceChildren(icon('sort'), sort.label);
}

function renderSection() {
  const group = currentGroup();
  byId('list-view').hidden = section === 'review' || section === 'settings' || Boolean(group);
  byId('review-view').hidden = section !== 'review';
  byId('group-view').hidden = !group;
  byId('settings-view').hidden = section !== 'settings';

  if (section === 'review') {
    renderReview();
  }
  if (section === 'settings') {
    renderSettings();
  }
  if (group) {
    byId('group-view').replaceChildren(...groupPage(group, links, {
      onAdd: () => showAddLinks(group),
      onOpen: () => openGroup(group.id),
      onRemove: link => removeFromGroup(group, link)
    }));
  }
}

function renderReview() {
  const { broken, expired, unused } = linksToReview(links);
  const row = (link, options) => reviewRow(link, { onDelete: () => showDelete(link), ...options });
  const sections = [
    broken.length ? reviewSection('Not responding', 'The page did not answer in the last check.', broken.map(link =>
      row(link, { note: checkNote(link), fix: 'Edit address', onFix: () => showEdit(link) }))) : null,
    expired.length ? reviewSection('Expired', 'They no longer open.', expired.map(link =>
      row(link, isPastExpiry(link)
        ? { note: endNote(link), fix: 'Extend', onFix: () => showEdit(link, 'expiresAt') }
        : { note: endNote(link), fix: 'Raise limit', onFix: () => showEdit(link, 'clickLimit') }))) : null,
    unused.length ? reviewSection('Never opened', 'Saved more than 7 days ago.', unused.map(link =>
      row(link, { fix: 'Keep', onFix: () => keep(link) }))) : null
  ].filter(Boolean);
  byId('review').replaceChildren(...(sections.length
    ? sections
    : [element('p', { class: 'box empty' }, 'Nothing to review. All your links work and you use them.')]));
}

async function keep(link) {
  try {
    await api.keepLink(link.id);
    await refresh();
    showToast(`/${link.code} stays. It won't be listed here again.`);
  } catch (error) {
    showToast(error.message, true);
  }
}

async function checkLinks() {
  const button = byId('check-links');
  button.disabled = true;
  byId('check-label').textContent = 'Checking…';
  try {
    const { checked, notResponding } = await api.checkLinks();
    if (!document.querySelector('dialog[open]')) {
      await refresh();
    }
    showToast(`${linkCount(checked)} checked, ${notResponding ? `${notResponding} not responding` : 'all working'}`);
  } catch (error) {
    showToast(error.message, true);
  } finally {
    button.disabled = false;
    byId('check-label').textContent = 'Check links now';
  }
}

function renderSettings() {
  byId('windows-card').hidden = !startup.isSupported;
  byId('toggle-startup').setAttribute('aria-checked', String(startup.isEnabled));
  byId('hotkey-now').hidden = !hotkey;
  byId('hotkey-now').textContent = hotkey?.replaceAll('+', ' ') ?? '';
  byId('choose-hotkey').textContent = hotkey ? 'Change' : 'Choose';
  byId('add-to-desktop').hidden = !canAddToDesktop;
  byId('desktop-added').hidden = canAddToDesktop;
  byId('keyword-example').textContent = (mostUsed(links, 1)[0] ?? links[0])?.code ?? 'github';
  byId('toggle-automatic').setAttribute('aria-checked', String(automaticBackup.isEnabled));
  const last = automaticBackup.last ? ` Last one: ${dayText(new Date(`${automaticBackup.last}T00:00`))}.` : '';
  byId('automatic-note').textContent = `${automaticBackup.isEnabled ? 'One file a week.' : 'Off. It saves one file a week.'}${last}`;
  byId('automatic-note').title = automaticBackup.folder;
}

function renderPressedKeys(keys) {
  pressedKeys = keys;
  byId('hotkey-keys').textContent = keys.replaceAll('+', ' ') || 'Press the keys';
  byId('save-hotkey').disabled = !/^\w+\+\w+\+(Shift\+)?[A-Z0-9]$/.test(keys);
}

function showHotkey() {
  renderPressedKeys('');
  byId('remove-hotkey').hidden = !hotkey;
  showError(byId('hotkey-dialog'), null);
  byId('hotkey-dialog').showModal();
}

function readKeys(event) {
  const key = String.fromCharCode(event.keyCode);
  const isCharacter = /[A-Z0-9]/.test(key);
  if (!isCharacter && event.key !== 'Control' && event.key !== 'Alt') {
    return;
  }

  event.preventDefault();
  renderPressedKeys([event.ctrlKey && 'Ctrl', event.altKey && 'Alt', event.shiftKey && 'Shift', isCharacter && key]
    .filter(Boolean).join('+'));
  showError(byId('hotkey-dialog'), isCharacter && byId('save-hotkey').disabled
    ? `${pressedKeys.replaceAll('+', ' ')} is not enough. Hold at least two of Ctrl, Alt and Shift too.`
    : null);
}

async function changeHotkey(change, message) {
  try {
    await change();
    hotkey = (await api.getHotkey()).keys;
    byId('hotkey-dialog').close();
    renderSettings();
    showToast(message);
  } catch (error) {
    showError(byId('hotkey-dialog'), error.message);
  }
}

function showKeyword() {
  byId('keyword-url').textContent = `${location.origin}/%s`;
  byId('keyword-dialog').showModal();
}

function showBookmark() {
  byId('bookmark-page').textContent = location.origin;
  showError(byId('bookmark-dialog'), null);
  byId('bookmark-dialog').showModal();
}

async function copyText(button) {
  try {
    await navigator.clipboard.writeText(byId(button.dataset.copy).textContent);
    button.textContent = 'Copied';
    setTimeout(() => { button.textContent = 'Copy'; }, 2000);
  } catch {
    getSelection().selectAllChildren(byId(button.dataset.copy));
  }
}

async function loadAutomaticBackup() {
  automaticBackup = await api.getAutomaticBackup();
  renderSettings();
}

async function toggleAutomaticBackup() {
  try {
    await api.saveAutomatically(!automaticBackup.isEnabled);
    await loadAutomaticBackup();
    showToast(automaticBackup.isEnabled
      ? 'On: Piccino saves a backup every week and keeps the last 4'
      : 'Off: remember to save a backup yourself');
  } catch (error) {
    showToast(error.message, true);
  }
}

function renderBulk(visible) {
  for (const id of checkedIds) {
    if (!visible.some(link => link.id === id)) {
      checkedIds.delete(id);
    }
  }

  byId('bulk').hidden = !isSelecting;
  for (const name of ['bulk-tag', 'bulk-group', 'bulk-delete']) {
    byId(name).disabled = checkedIds.size === 0;
  }
  byId('bulk-count').textContent = `${checkedIds.size} selected`;
  byId('bulk-all-label').textContent = checkedIds.size > 0 && checkedIds.size === visible.length ? 'Select none' : 'Select all';
}

function renderTagPickers() {
  const known = id => (tags.some(tag => tag.id === id) ? id : null);
  createTagId = known(createTagId);
  editTagId = known(editTagId);

  for (const [button, id] of [[byId('create-tag'), createTagId], [byId('edit-tag'), editTagId]]) {
    const tag = tags.find(item => item.id === id);
    button.replaceChildren(
      tagDot(tag?.color ?? ''),
      element('span', { class: 'picker-label' }, tag?.name ?? 'None'),
      icon('chevron'));
  }

  byId('edit-groups').replaceChildren(
    icon('group'),
    element('span', { class: 'picker-label' },
      groups.filter(isGroupChosen).map(group => `/${group.name}`).join(', ') || 'None'),
    icon('chevron'));
}

function renderTags() {
  byId('tag-list').replaceChildren(...tags.map(tag => tagRow(tag, {
    onSave: value => submit(tagsDialog, null, async () => {
      await api.updateTag(tag.id, value);
      await refresh();
    }),
    onDelete: () => submit(tagsDialog, null, async () => {
      await api.deleteTag(tag.id);
      await refresh();
      showToast(`Tag ${tag.name} deleted`);
    })
  })));
  byId('no-tags').hidden = tags.length > 0;
  byId('new-tag-color').replaceChildren(colorPicker('color', unusedColor(tags)));
}

function renderPinned() {
  const pinned = pinnedLinks(links);
  const suggested = mostUsed(links, 5);
  const isHome = section === 'all' && !search;
  byId('pinned').hidden = !isHome || pinned.length === 0;
  byId('pinned').replaceChildren(...pinned.map(quickLink));
  byId('pin-tip').hidden = !isHome || pinned.length > 0 || suggested.length === 0 || localStorage.getItem('pin-tip') === 'done';
  byId('pin-tip-links').textContent = suggested.map(link => `/${link.code}`).join('  ');
  byId('pin-suggested-label').textContent = `Pin ${linkCount(suggested.length)}`;
}

function renderGroups() {
  byId('group-list').replaceChildren(...groups.map(group => groupRow(group, links, {
    onSave: value => submit(groupsDialog, null, async () => {
      await finishDelete();
      await api.updateGroup(group.id, value);
      await refresh();
    }),
    onDelete: () => submit(groupsDialog, null, async () => {
      await api.deleteGroup(group.id);
      await refresh();
      showToast(`Group /${group.name} deleted`);
    })
  })));
  byId('no-groups').hidden = groups.length > 0;
}

function render() {
  const focusedKey = document.activeElement?.dataset.key;
  const visible = visibleLinks();
  const selected = visible.find(link => link.id === selectedId)
    ?? visible[0]
    ?? links.find(link => link.id === selectedId)
    ?? [...links].sort(sort.compare)[0];

  renderSidebar();
  renderPinned();
  renderListHead(visible);
  renderBulk(visible);
  renderSection();

  byId('links').hidden = visible.length === 0;
  byId('links').classList.toggle('selecting', isSelecting);
  byId('links').replaceChildren(...visible.map(link => linkRow(link, {
    selected: link === selected,
    selecting: isSelecting,
    checked: checkedIds.has(link.id),
    onSelect: () => select(link),
    onCheck: checked => {
      if (checked) {
        checkedIds.add(link.id);
      } else {
        checkedIds.delete(link.id);
      }
      render();
    }
  })));

  byId('empty').hidden = visible.length > 0;
  byId('reset-filters').hidden = links.length === 0;
  byId('empty-text').textContent = links.length === 0
    ? 'You don\'t have any links yet. Create the first one above.'
    : search.trim() ? 'No links match your search.' : 'No links with this tag yet.';

  const detailScroll = detail.scrollTop;
  detail.hidden = !selected;
  detail.replaceChildren(...(selected ? linkDetail(selected, groups.filter(group => group.linkIds.includes(selected.id)), {
    onCopy: () => copy(selected),
    onPin: () => togglePin(selected),
    onEdit: () => showEdit(selected),
    onReactivate: () => reactivate(selected),
    onQr: () => showQr(selected)
  }) : []));
  detail.scrollTop = detailScroll;
  byId('overview').hidden = links.length === 0;
  byId('overview').replaceChildren(...overview(links));

  restoreFocus(focusedKey);
}

function restoreFocus(key) {
  if (key) {
    document.querySelector(`[data-key="${key}"]`)?.focus({ preventScroll: true });
  }
}

async function refresh() {
  try {
    [links, tags, groups] = await Promise.all([api.getLinks(), api.getTags(), api.getGroups()]);
  } catch (error) {
    showToast(error.message, true);
    return;
  }

  hideDeleted();
  if (section !== 'review' && section !== 'settings' && !currentTag() && !currentGroup()) {
    section = 'all';
  }

  const focusedKey = document.activeElement?.dataset.key;
  render();
  renderTagPickers();
  renderTags();
  renderGroups();
  renderCommand();
  restoreFocus(focusedKey);
}

function hideDeleted() {
  const link = links.find(item => item.id === deletion?.link.id);
  if (link) {
    links = links.filter(item => item !== link);
    groups = groups.map(group => ({ ...group, linkIds: group.linkIds.filter(id => id !== link.id) }));
    tags = tags.map(tag => (tag.id === link.tag?.id ? { ...tag, linkCount: tag.linkCount - 1 } : tag));
  }
}

function resetFilters() {
  section = 'all';
  search = '';
}

function select(link) {
  selectedId = link.id;
  render();
  if (detail.getBoundingClientRect().top > innerHeight - 100) {
    detail.scrollIntoView();
  }
}

function showMenu(button, items) {
  menu.hidePopover();
  menu.replaceChildren(...items.map(item => element('button', {
    type: 'button',
    class: item.className,
    role: item.toggle ? 'menuitemcheckbox' : item.checked === undefined ? 'menuitem' : 'menuitemradio',
    'aria-checked': item.checked === undefined ? null : String(item.checked),
    onclick: event => {
      if (item.toggle) {
        event.currentTarget.ariaChecked = String(item.toggle());
        return;
      }
      menu.hidePopover();
      item.run();
    }
  },
    item.toggle ? element('span', { class: 'check' }) : null,
    item.dot === undefined ? null : tagDot(item.dot),
    item.icon ? icon(item.icon) : null,
    item.label,
    item.note ? element('span', { class: 'menu-note' }, item.note) : null,
    item.checked && !item.toggle ? icon('check') : null)));

  (button.closest('dialog') ?? document.body).append(menu);
  menuButton = button;
  button.setAttribute('aria-expanded', 'true');

  const target = button.getBoundingClientRect();
  menu.style.minWidth = `${Math.max(190, target.width)}px`;
  menu.style.maxHeight = 'none';
  menu.showPopover();

  const spaceBelow = innerHeight - target.bottom - 16;
  const spaceAbove = target.top - 16;
  const below = menu.offsetHeight <= spaceBelow || spaceBelow >= spaceAbove;
  menu.style.maxHeight = `${below ? spaceBelow : spaceAbove}px`;
  menu.style.top = `${below ? target.bottom + 8 : target.top - menu.offsetHeight - 8}px`;

  const alignRight = target.left + menu.offsetWidth > innerWidth - 20;
  menu.style.left = `${alignRight ? target.right - menu.offsetWidth : target.left}px`;
  menu.querySelector('button').focus({ preventScroll: true });
}

async function copy(link) {
  try {
    await navigator.clipboard.writeText(`${location.origin}/${link.path ?? link.code}`);
    showToast(`Link /${link.code} copied`);
  } catch {
    showToast('Your browser doesn\'t allow copying the link.', true);
  }
}

function localDateTime(value) {
  const date = new Date(value);
  return new Date(date - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}

function showEdit(link, focus = 'targetUrl') {
  openLink = link;
  byId('edit-title').textContent = `Edit /${link.code}`;
  openEditDialog(link, focus);
}

function openEditDialog(link, focus) {
  editTagId = link.tag?.id ?? null;
  editGroups = new Map();
  const fields = editForm.elements;
  fields.targetUrl.value = link.targetUrl;
  fields.code.value = link.code;
  fields.title.value = link.title;
  fields.clickLimit.value = link.clickLimit ?? '';
  fields.expiresAt.value = link.expiresAt ? localDateTime(link.expiresAt) : '';
  fields.acceptsExtra.checked = link.acceptsExtra;
  byId('edit-extra-note').textContent = `/${link.code}/page opens a page inside the address`;
  renderTagPickers();
  renderExpiry();
  showError(editForm, null);
  editDialog.showModal();
  fields[focus].focus();
}

function renderExpiry() {
  const { expiresAt } = editForm.elements;
  expiresAt.classList.toggle('unset', !expiresAt.value && !expiresAt.validity.badInput);
}

async function saveEditGroups(link) {
  const changed = groups.filter(group => isGroupChosen(group) !== isInGroup(group));
  for (const group of changed) {
    await api.updateGroup(group.id, {
      name: group.name,
      linkIds: isInGroup(group) ? group.linkIds.filter(id => id !== link.id) : [...group.linkIds, link.id]
    });
  }
}

function showTags(onCreated = null) {
  useNewTag = onCreated;
  showError(tagsDialog, null);
  tagForm.reset();
  renderTags();
  tagsDialog.showModal();
  tagForm.elements.name.focus();
}

function showGroups(onCreated = null) {
  useNewGroup = onCreated;
  showError(groupsDialog, null);
  groupForm.reset();
  renderGroups();
  groupsDialog.showModal();
  groupForm.elements.name.focus();
}

async function addToGroup(group, ids) {
  await finishDelete();
  await api.updateGroup(group.id, { name: group.name, linkIds: [...new Set([...group.linkIds, ...ids])] });
  stopSelecting();
  await refresh();
  showToast(`${linkCount(ids.length)} added to /${group.name}`);
}

async function saveGroupOrder(group, ids, message) {
  try {
    await finishDelete();
    await api.updateGroup(group.id, { name: group.name, linkIds: ids });
    await refresh();
    if (message) {
      showToast(message);
    }
  } catch (error) {
    render();
    showToast(error.message, true);
  }
}

async function removeFromGroup(group, link) {
  try {
    await finishDelete();
    await api.updateGroup(group.id, { name: group.name, linkIds: group.linkIds.filter(id => id !== link.id) });
    await refresh();
    showToast(`/${link.code} removed from /${group.name}`);
  } catch (error) {
    showToast(error.message, true);
  }
}

function showAddLinks(group) {
  addableLinks = links
    .filter(link => !group.linkIds.includes(link.id))
    .sort((a, b) => a.code.localeCompare(b.code, 'en'));
  byId('add-title').textContent = `Add links to /${group.name}`;
  byId('add-empty').hidden = addableLinks.length > 0;
  addForm.hidden = addableLinks.length === 0;
  byId('add-list').replaceChildren(...addableLinks.map(link => choice(`/${link.code}`, link.title)));
  showError(addDialog, null);
  renderAddLinks();
  addDialog.showModal();
}

function renderAddLinks() {
  const chosen = byId('add-list').querySelectorAll('input:checked').length;
  byId('add-submit').textContent = `Add ${linkCount(chosen)}`;
  byId('add-submit').disabled = chosen === 0;
}

function showGroupMenu(button, optionsOf, onCreated) {
  const manage = () => showGroups(onCreated);
  if (groups.length === 0) {
    manage();
    return;
  }
  showMenu(button, groupItems(groups, optionsOf, manage));
}

async function openGroup(id) {
  try {
    await finishDelete();
    const { opened, skipped } = await api.openGroup(id);
    await refresh();
    showToast(`${linkCount(opened)} opened${skipped ? `, ${skipped} skipped` : ''}`, opened === 0);
  } catch (error) {
    showToast(error.message, true);
  }
}

function showImport() {
  bookmarks = [];
  importForm.hidden = true;
  importDialog.querySelector('.steps').hidden = false;
  showError(importDialog, null);
  importDialog.showModal();
}

function renderImport() {
  const boxes = [...byId('import-list').querySelectorAll('input')];
  const chosen = boxes.filter(box => box.checked).length;
  byId('import-count').textContent = `${chosen} of ${boxes.length} selected`;
  byId('import-all').checked = chosen === boxes.length;
  byId('import-submit').textContent = `Import ${linkCount(chosen)}`;
  byId('import-submit').disabled = chosen === 0;
}

async function readFile(input) {
  const [file] = input.files;
  const text = file ? await file.text() : null;
  input.value = '';
  return text;
}

async function saveBackup() {
  try {
    const today = new Date();
    const date = new Date(today - today.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
    download(await api.getBackup(), `piccino-${date}.json`);
  } catch (error) {
    showToast(error.message, true);
  }
}

async function restoreBackup(text) {
  try {
    const backup = JSON.parse(text);
    await finishDelete();
    const { added, skipped } = await api.restoreBackup(backup);
    resetFilters();
    await refresh();
    showToast(`${linkCount(added)} restored${skipped ? `, ${skipped} already there` : ''}`);
  } catch (error) {
    const invalid = error instanceof SyntaxError || error.status === 400;
    showToast(invalid ? 'This file is not a Piccino backup.' : error.message, true);
  }
}

async function addToDesktop() {
  try {
    await api.createShortcut();
    canAddToDesktop = false;
    renderSettings();
    showToast('Piccino icon added to the desktop');
  } catch (error) {
    showToast(error.message, true);
  }
}

async function toggleStartup() {
  try {
    await api.startWithWindows(!startup.isEnabled);
    startup = await api.getStartup();
    renderSettings();
    showToast(startup.isEnabled
      ? 'On: when you turn on your PC, Piccino starts by itself and short names work right away'
      : 'Off: when you turn on your PC, open Piccino yourself to use short names');
  } catch (error) {
    showToast(error.message, true);
  }
}

async function showQr(link) {
  openLink = link;
  byId('qr-title').textContent = `QR code for /${link.code}`;
  qrImage.alt = `QR code for ${link.targetUrl}`;
  qrImage.hidden = true;
  byId('qr-download').disabled = true;
  showError(qrDialog, null);
  qrDialog.showModal();

  try {
    const image = await api.getQrCode(link.id);
    if (openLink !== link) {
      return;
    }
    URL.revokeObjectURL(qrImage.src);
    qrImage.src = URL.createObjectURL(image);
    qrImage.hidden = false;
    byId('qr-download').disabled = false;
  } catch (error) {
    showError(qrDialog, error.message);
  }
}

function askToConfirm({ title, text, button, run }) {
  confirmAction = run;
  byId('delete-title').textContent = title;
  byId('delete-text').textContent = text;
  byId('delete-confirm').textContent = button;
  deleteDialog.querySelector('.actions').hidden = false;
  showError(deleteDialog, null);
  deleteDialog.showModal();
}

function showDelete(link) {
  askToConfirm({
    title: `Delete /${link.code}?`,
    text: 'You can undo it for 10 seconds. After that, the link and its clicks are gone.',
    button: 'Delete',
    run: () => {
      deleteDialog.close();
      editDialog.close();
      return deleteLink(link);
    }
  });
}

async function deleteLink(link) {
  await finishDelete();
  const end = Date.now() + 10000;
  const countDown = () => {
    const seconds = Math.ceil((end - Date.now()) / 1000);
    byId('undo-seconds').textContent = `${Math.max(0, seconds)}s`;
    if (seconds <= 0) {
      finishDelete();
    }
  };
  deletion = { link, timer: setInterval(countDown, 200) };
  countDown();
  byId('undo-text').textContent = `Deleted /${link.code}`;
  byId('undo').hidden = false;
  await refresh();
}

function finishDelete() {
  if (!deletion) {
    return;
  }

  clearInterval(deletion.timer);
  byId('undo').hidden = true;
  deletion.finished ??= (async () => {
    const { id } = deletion.link;
    const error = await api.deleteLink(id).then(() => null, reason => reason);
    deletion = null;
    if (error && error.status !== 404) {
      await refresh();
      showToast(error.message, true);
    }
  })();
  return deletion.finished;
}

const finishDeleteOf = code => (deletion?.link.code.toLowerCase() === code.trim().toLowerCase() ? finishDelete() : null);

async function runBulk(action, message) {
  try {
    await action();
    stopSelecting();
    await refresh();
    showToast(message);
  } catch (error) {
    await refresh();
    showToast(error.message, true);
  }
}

function showBulkDelete() {
  const ids = [...checkedIds];
  const count = linkCount(ids.length);
  askToConfirm({
    title: `Delete ${count}?`,
    text: ids.length === 1
      ? 'The link and its clicks will be permanently deleted.'
      : 'The links and their clicks will be permanently deleted.',
    button: `Delete ${count}`,
    run: () => {
      deleteDialog.close();
      return runBulk(() => api.deleteLinks(ids), `${count} deleted`);
    }
  });
}

function stopSelecting() {
  isSelecting = false;
  checkedIds.clear();
}

function changeCheckedTag(id) {
  const ids = [...checkedIds];
  return runBulk(() => api.changeTag(ids, id), `Tag changed on ${linkCount(ids.length)}`);
}

async function reactivate(link) {
  const field = isPastExpiry(link) ? 'expiresAt' : 'clickLimit';
  try {
    await api.updateLink(link.id, { ...link, tagId: link.tag?.id, [field]: null });
    await refresh();
    showToast(field === 'expiresAt' ? 'Expiry date removed' : 'Click limit removed');
  } catch (error) {
    showToast(error.message, true);
  }
}

async function savePinned(ids, message) {
  try {
    await finishDelete();
    await api.pinLinks(ids);
    localStorage.setItem('pin-tip', 'done');
    await refresh();
    if (message) {
      showToast(message);
    }
  } catch (error) {
    render();
    showToast(error.message, true);
  }
}

function togglePin(link) {
  const ids = pinnedLinks(links).map(item => item.id);
  return ids.includes(link.id)
    ? savePinned(ids.filter(id => id !== link.id), `/${link.code} unpinned`)
    : savePinned([...ids, link.id], `/${link.code} pinned`);
}

async function submit(container, button, action) {
  menu.hidePopover();
  showError(container, null);
  if (button) {
    button.disabled = true;
  }
  try {
    await action();
  } catch (error) {
    showError(container, error.message);
  } finally {
    if (button) {
      button.disabled = false;
    }
  }
}

const commandMode = () => {
  const text = commandText.value.trim();
  if (isCreating || hasProtocol(text)) {
    return 'save';
  }
  if (!text) {
    return 'idle';
  }
  return looksLikeAddress(text) && findMatches(text, links, groups).length === 0 ? 'save' : 'find';
};

function renderCommand() {
  const mode = commandMode();
  commandText.placeholder = isCreating ? 'Paste or type the address to save' : 'Find a link by name, or paste an address';
  byId('command-key').hidden = mode !== 'idle';
  byId('command-clear').hidden = !commandText.value;
  byId('new-link').hidden = mode === 'save';
  byId('paste-address').hidden = mode !== 'save';
  byId('command-fields').hidden = mode !== 'save';
  command.classList.toggle('used', mode !== 'idle');
  renderResults(mode);
  if (mode === 'save') {
    byId('command-note').textContent = commandNote();
  }
}

function commandMatches() {
  const text = commandText.value.trim();
  const matches = findMatches(text, links, groups);
  return matches.length || similar.text !== text ? matches : matchByName(similar.name, links, groups);
}

async function findSimilar() {
  const text = commandText.value.trim();
  if (commandMode() !== 'find' || findMatches(text, links, groups).length) {
    return;
  }

  const { name } = await api.findSimilar(text.replace(/^\//, '')).catch(() => ({ name: null }));
  if (commandText.value.trim() === text) {
    similar = { text, name };
    renderCommand();
  }
}

function renderResults(mode) {
  const matches = mode === 'find' ? commandMatches() : [];
  const isGuess = matches.length > 0 && similar.text === commandText.value.trim();
  const shown = matches.slice(0, 5);
  const matchingLinks = matches.filter(match => match.groupId === undefined && match.path === undefined).length;
  const deeper = matches.find(match => match.acceptsExtra);
  activeResult = Math.min(activeResult, Math.max(0, shown.length - 1));

  byId('results').hidden = mode !== 'find';
  commandText.setAttribute('aria-expanded', String(mode === 'find'));
  byId('result-list').replaceChildren(...shown.map((match, index) =>
    resultRow(match, index === activeResult, () => openMatch(match))));
  if (shown.length) {
    commandText.setAttribute('aria-activedescendant', `result-${shown[activeResult].key}`);
  } else {
    commandText.removeAttribute('aria-activedescendant');
  }
  byId('results-tip').textContent = isGuess ? 'Did you mean this one?' : shown.length
    ? deeper ? `Add words after the name to go deeper: ${deeper.code} page` : ''
    : 'Nothing found. Paste an address to save a new link.';
  byId('show-all').hidden = matches.length <= shown.length || matchingLinks === 0;
  byId('show-all').textContent = `Show all ${linkCount(matchingLinks)}`;
}

function commandNote() {
  const text = commandText.value.trim();
  const code = commandCode.value.trim();
  const isUsed = [...links.map(link => link.code), ...groups.map(group => group.name)]
    .some(name => name.toLowerCase() === code.toLowerCase());
  if (code && isUsed) {
    return `/${code} is already in use. Choose another name.`;
  }
  if (code && !/^[a-z\d-]+$/i.test(code)) {
    return 'The short name can have only letters, numbers and hyphens.';
  }
  if (!looksLikeAddress(text)) {
    return code
      ? `Paste the address to open with ${location.host}/${code}`
      : 'Paste the address above. If you leave the name empty, Piccino takes it from the site.';
  }
  const address = suggestionFor === text && cleanAddress ? cleanAddress : toAddress(text);
  const saved = links.find(link => sameAddress(link.targetUrl, address));
  if (saved) {
    return `You already saved this address as /${saved.code}.`;
  }
  if (address !== toAddress(text)) {
    return `Tracking removed from the address: ${address.replace(/^https?:\/\/(www\.)?/i, '')}`;
  }
  return code ? `You will open it with ${location.host}/${code}` : 'Piccino takes the short name from the site.';
}

function clearCommand() {
  isCreating = false;
  suggestionFor = '';
  cleanAddress = '';
  activeResult = 0;
  createTagId = null;
  for (const field of [commandText, commandCode, commandTitle]) {
    field.value = '';
    delete field.dataset.typed;
  }
  showError(command, null);
  renderTagPickers();
  renderCommand();
}

function startNewLink({ address = '', title = '' } = {}) {
  clearCommand();
  openSection('all');
  isCreating = true;
  commandText.value = address;
  commandTitle.value = title;
  if (title) {
    commandTitle.dataset.typed = 'true';
  }
  renderCommand();
  suggest();
  (address ? commandCode : commandText).focus();
}

async function suggest() {
  const text = commandText.value.trim();
  if (commandMode() !== 'save' || !looksLikeAddress(text) || suggestionFor === text) {
    return;
  }

  suggestionFor = text;
  cleanAddress = '';
  const suggestion = await api.suggestLink(toAddress(text)).catch(() => ({ code: '', title: '', targetUrl: toAddress(text) }));
  if (suggestionFor !== text) {
    return;
  }
  cleanAddress = suggestion.targetUrl;
  for (const [field, value] of [[commandCode, suggestion.code], [commandTitle, suggestion.title]]) {
    if (!field.dataset.typed) {
      field.value = value;
    }
  }
  renderCommand();
}

function openMatch(match) {
  if (match.groupId !== undefined) {
    openGroup(match.groupId);
  }
  setTimeout(clearCommand);
}

let suggestTimer;

commandText.addEventListener('input', () => {
  activeResult = 0;
  showError(command, null);
  renderCommand();
  clearTimeout(suggestTimer);
  suggestTimer = setTimeout(() => {
    suggest();
    findSimilar();
  }, 150);
});

for (const field of [commandCode, commandTitle]) {
  field.addEventListener('input', () => {
    if (field.value) {
      field.dataset.typed = 'true';
    } else {
      delete field.dataset.typed;
    }
    showError(command, null);
    renderCommand();
  });
}

commandText.addEventListener('keydown', event => {
  const matches = commandMode() === 'find' ? commandMatches().slice(0, 5) : [];
  const step = { ArrowDown: 1, ArrowUp: -1 }[event.key];
  if (matches.length === 0) {
    return;
  }
  if (step) {
    event.preventDefault();
    activeResult = Math.min(matches.length - 1, Math.max(0, activeResult + step));
    renderCommand();
  }
  if (event.key === 'c' && (event.ctrlKey || event.metaKey) && commandText.selectionStart === commandText.selectionEnd) {
    event.preventDefault();
    copy(matches[activeResult]);
  }
});

command.addEventListener('keydown', event => {
  if (event.key === 'Escape' && commandMode() !== 'idle') {
    event.preventDefault();
    clearCommand();
    commandText.focus();
  }
});

command.addEventListener('submit', event => {
  event.preventDefault();
  const mode = commandMode();
  if (mode === 'find') {
    byId('result-list').querySelector('.active')?.click();
  }
  if (mode !== 'save') {
    return;
  }

  submit(command, command.querySelector('[type="submit"]'), async () => {
    const text = commandText.value.trim();
    await finishDeleteOf(commandCode.value);
    const link = await api.createLink({
      targetUrl: text && toAddress(text),
      code: commandCode.value,
      title: commandTitle.value,
      tagId: createTagId
    });
    clearCommand();
    selectedId = link.id;
    resetFilters();
    await refresh();
    document.querySelector('.link.selected').scrollIntoView({ block: 'nearest' });
    showToast(`Link /${link.code} saved`);
  });
});

byId('new-link').addEventListener('click', () => startNewLink());

byId('command-clear').addEventListener('click', () => {
  if (isCreating) {
    commandText.value = '';
    commandText.dispatchEvent(new Event('input'));
  } else {
    clearCommand();
  }
  commandText.focus();
});

byId('cancel-link').addEventListener('click', () => {
  clearCommand();
  commandText.focus();
});

byId('paste-address').addEventListener('click', async () => {
  try {
    commandText.value = (await navigator.clipboard.readText()).trim();
    commandText.dispatchEvent(new Event('input'));
  } catch {
    showToast('Your browser doesn\'t allow pasting here. Press Ctrl + V.', true);
  }
  commandText.focus();
});

byId('show-all').addEventListener('click', () => {
  const text = commandText.value.trim().replace(/^\//, '');
  clearCommand();
  openSection('all');
  search = text;
  render();
});

byId('clear-search').addEventListener('click', () => {
  search = '';
  render();
  commandText.focus();
});

document.addEventListener('focusin', event => {
  byId('results').classList.toggle('closed', !command.contains(event.target));
});

document.addEventListener('pointerdown', event => {
  byId('results').classList.toggle('closed', !command.contains(event.target));
});

editForm.addEventListener('submit', event => {
  event.preventDefault();
  submit(editForm, event.submitter, async () => {
    const fields = editForm.elements;
    if (fields.clickLimit.validity.badInput || fields.clickLimit.validity.stepMismatch) {
      throw new Error('The click limit must be a whole number.');
    }
    if (fields.expiresAt.validity.badInput) {
      throw new Error('Complete the expiry date and time.');
    }

    const values = {
      targetUrl: fields.targetUrl.value,
      code: fields.code.value,
      title: fields.title.value,
      tagId: editTagId,
      clickLimit: fields.clickLimit.value ? Number(fields.clickLimit.value) : null,
      expiresAt: fields.expiresAt.value ? new Date(fields.expiresAt.value).toISOString() : null,
      acceptsExtra: fields.acceptsExtra.checked
    };
    await (editGroups.size ? finishDelete() : finishDeleteOf(values.code));
    const link = await api.updateLink(openLink.id, values);
    try {
      await saveEditGroups(link);
    } catch {
      await refresh();
      throw new Error('The link was saved, but its groups were not. Check them and press Save again.');
    }
    selectedId = link.id;
    editDialog.close();
    await refresh();
    showToast(`Link /${link.code} saved`);
  });
});

tagForm.addEventListener('submit', event => {
  event.preventDefault();
  submit(tagsDialog, event.submitter, async () => {
    const { name, color } = tagForm.elements;
    const tag = await api.createTag({ name: name.value, color: color.value });
    tagForm.reset();
    await refresh();
    if (useNewTag) {
      tagsDialog.close();
      await useNewTag(tag.id);
      return;
    }
    name.focus();
  });
});

groupForm.addEventListener('submit', event => {
  event.preventDefault();
  submit(groupsDialog, event.submitter, async () => {
    const { name } = groupForm.elements;
    const group = await api.createGroup({ name: name.value, linkIds: [] });
    groupForm.reset();
    await refresh();
    if (useNewGroup) {
      groupsDialog.close();
      await useNewGroup(group);
      return;
    }
    name.focus();
  });
});

addForm.addEventListener('change', renderAddLinks);

addForm.addEventListener('submit', event => {
  event.preventDefault();
  submit(addDialog, event.submitter, async () => {
    const boxes = [...byId('add-list').querySelectorAll('input')];
    await addToGroup(currentGroup(), addableLinks.filter((_, index) => boxes[index].checked).map(link => link.id));
    addDialog.close();
  });
});

importForm.addEventListener('submit', event => {
  event.preventDefault();
  submit(importDialog, event.submitter, async () => {
    const boxes = [...byId('import-list').querySelectorAll('input')];
    await finishDelete();
    const { added, skipped } = await api.importLinks(bookmarks.filter((_, index) => boxes[index].checked));
    importDialog.close();
    resetFilters();
    await refresh();
    showToast(`${linkCount(added)} imported${skipped ? `, ${skipped} skipped` : ''}`);
  });
});

importForm.addEventListener('change', event => {
  if (event.target === byId('import-all')) {
    byId('import-list').querySelectorAll('input').forEach(box => { box.checked = event.target.checked; });
  }
  renderImport();
});

byId('choose-bookmarks').addEventListener('click', () => byId('bookmarks-file').click());

byId('bookmarks-file').addEventListener('change', async event => {
  const text = await readFile(event.target);
  if (text === null) {
    return;
  }

  const saved = new Set(links.map(link => link.targetUrl));
  const found = readBookmarks(text);
  bookmarks = found.filter(bookmark => !saved.has(bookmark.targetUrl));
  importForm.hidden = bookmarks.length === 0;
  importDialog.querySelector('.steps').hidden = bookmarks.length > 0;
  showError(importDialog, bookmarks.length
    ? null
    : found.length ? 'You have already saved all these bookmarks.' : 'There are no bookmarks in this file.');
  byId('import-list').replaceChildren(...bookmarks.map(({ title, targetUrl }) => choice(title || targetUrl, targetUrl)));
  renderImport();
});

byId('backup-file').addEventListener('change', async event => {
  const text = await readFile(event.target);
  if (text !== null) {
    await restoreBackup(text);
  }
});

byId('qr-download').addEventListener('click', () => submit(qrDialog, null, async () =>
  download(await toPng(qrImage), `piccino-${openLink.code}.png`)));

byId('pin-suggested').addEventListener('click', () => {
  const suggested = mostUsed(links, 5);
  savePinned(suggested.map(link => link.id), `${linkCount(suggested.length)} pinned. Drag them to change the order.`);
});

byId('skip-pins').addEventListener('click', () => {
  localStorage.setItem('pin-tip', 'done');
  render();
  commandText.focus();
});

sortable(byId('pinned'), '.quick', {
  stepOf: event => (event.ctrlKey ? { ArrowLeft: -1, ArrowRight: 1 }[event.key] : 0),
  getSave: () => savePinned,
  onCancel: render
});

sortable(byId('group-view'), '.group-row', {
  stepOf: event => (event.target.closest('.group-grip') ? { ArrowUp: -1, ArrowDown: 1 }[event.key] : 0),
  getSave: () => {
    const group = currentGroup();
    return (ids, message) => saveGroupOrder(group, ids, message);
  },
  onCancel: render
});

byId('check-links').addEventListener('click', checkLinks);

byId('manage-groups').addEventListener('click', () => showGroups());

byId('open-settings').addEventListener('click', () => {
  openSection('settings');
  loadAutomaticBackup().catch(() => {});
});

byId('set-up-keyword').addEventListener('click', showKeyword);

byId('set-up-bookmark').addEventListener('click', showBookmark);


document.querySelectorAll('[data-copy]').forEach(button => button.addEventListener('click', () => copyText(button)));

byId('toggle-automatic').addEventListener('click', toggleAutomaticBackup);

byId('import-bookmarks').addEventListener('click', showImport);

byId('save-backup').addEventListener('click', saveBackup);

byId('restore-backup').addEventListener('click', () => byId('backup-file').click());

byId('toggle-startup').addEventListener('click', toggleStartup);
byId('choose-hotkey').addEventListener('click', showHotkey);
byId('hotkey-dialog').addEventListener('keydown', readKeys);
byId('save-hotkey').addEventListener('click', () =>
  changeHotkey(() => api.setHotkey(pressedKeys), `${pressedKeys.replaceAll('+', ' ')} now opens Piccino`));
byId('remove-hotkey').addEventListener('click', () => changeHotkey(api.removeHotkey, 'Keyboard shortcut removed'));

byId('add-to-desktop').addEventListener('click', addToDesktop);

byId('undo-delete').addEventListener('click', async () => {
  const { link, timer } = deletion;
  clearInterval(timer);
  deletion = null;
  byId('undo').hidden = true;
  selectedId = link.id;
  await refresh();
  showToast(`Link /${link.code} is back`);
});

byId('delete-confirm').addEventListener('click', event => {
  submit(deleteDialog, event.currentTarget, confirmAction);
});

byId('reset-filters').addEventListener('click', () => {
  resetFilters();
  render();
  document.querySelector('.link-info').focus({ preventScroll: true });
});

byId('bulk-all').addEventListener('click', () => {
  const visible = visibleLinks();
  if (checkedIds.size === visible.length) {
    checkedIds.clear();
  } else {
    visible.forEach(link => checkedIds.add(link.id));
  }
  render();
});

byId('bulk-tag').addEventListener('click', event =>
  showMenu(event.currentTarget, tagItems(tags, undefined, changeCheckedTag, () => showTags(changeCheckedTag))));

byId('bulk-group').addEventListener('click', event => {
  const ids = [...checkedIds];
  showGroupMenu(event.currentTarget, group => ({
    note: linkCount(group.linkIds.length),
    icon: 'group',
    run: () => addToGroup(group, ids).catch(error => showToast(error.message, true))
  }), group => addToGroup(group, ids));
});

byId('bulk-delete').addEventListener('click', showBulkDelete);

byId('select').addEventListener('click', () => {
  isSelecting = true;
  render();
  byId('bulk-all').focus();
});

byId('bulk-cancel').addEventListener('click', () => {
  stopSelecting();
  render();
  byId('select').focus();
});

function chooseCreateTag(id) {
  createTagId = id;
  renderTagPickers();
}

function chooseEditTag(id) {
  editTagId = id;
  renderTagPickers();
}

function chooseEditGroup(group, chosen) {
  editGroups.set(group.id, chosen);
  renderTagPickers();
  return chosen;
}

byId('create-tag').addEventListener('click', event =>
  showMenu(event.currentTarget, tagItems(tags, createTagId, chooseCreateTag, () => showTags(chooseCreateTag))));

byId('edit-tag').addEventListener('click', event =>
  showMenu(event.currentTarget, tagItems(tags, editTagId, chooseEditTag, () => showTags(chooseEditTag))));

byId('edit-groups').addEventListener('click', event =>
  showGroupMenu(event.currentTarget, group => ({
    checked: isGroupChosen(group),
    toggle: () => chooseEditGroup(group, !isGroupChosen(group))
  }), group => chooseEditGroup(group, true)));

byId('edit-expiry').addEventListener('input', renderExpiry);
byId('edit-expiry').addEventListener('blur', renderExpiry);

byId('edit-delete').addEventListener('click', () => showDelete(openLink));

byId('manage-tags').addEventListener('click', () => showTags());

byId('sort').addEventListener('click', event => showMenu(event.currentTarget, sorts.map(item => ({
  label: item.label,
  checked: item === sort,
  run: () => {
    sort = item;
    localStorage.setItem('sort', item.value);
    render();
  }
}))));

menu.addEventListener('beforetoggle', event => {
  if (event.newState === 'closed') {
    menuButton.setAttribute('aria-expanded', 'false');
  }
});

menu.addEventListener('keydown', event => {
  if (event.key === 'Tab') {
    menu.hidePopover();
    return;
  }

  const step = { ArrowDown: 1, ArrowUp: -1 }[event.key];
  if (step) {
    event.preventDefault();
    const items = [...menu.children];
    items.at((items.indexOf(document.activeElement) + step) % items.length).focus();
  }
});

document.querySelectorAll('[data-close]').forEach(button =>
  button.addEventListener('click', () => button.closest('dialog').close()));

document.addEventListener('keydown', event => {
  if (byId('page').hidden) {
    return;
  }

  const { target, key } = event;
  if (key === '/' && !target.closest('input, textarea') && !document.querySelector('dialog[open]')) {
    event.preventDefault();
    commandText.focus();
    return;
  }

  const row = target.closest('.link-info');
  if (!row && target !== document.body && !(target === commandText && !commandText.value && !isCreating)) {
    return;
  }

  if (byId('list-view').hidden) {
    return;
  }

  const visible = visibleLinks();
  const step = { ArrowDown: 1, ArrowUp: -1 }[key];
  if (visible.length === 0 || (!step && key !== 'Enter') || document.querySelector('dialog[open], :popover-open')) {
    return;
  }

  const rows = [...document.querySelectorAll('.link')];
  const index = Math.max(0, rows.findIndex(item => (row ? item.contains(row) : item.classList.contains('selected'))));
  if (key === 'Enter' && isSelecting) {
    return;
  }

  event.preventDefault();
  if (key === 'Enter') {
    if (!event.repeat) {
      rows[index].querySelector('.code').click();
    }
    return;
  }

  const next = visible[Math.min(visible.length - 1, Math.max(0, index + step))];
  selectedId = next.id;
  render();
  if (row) {
    restoreFocus(`select-${next.id}`);
  }
  document.querySelector('.link.selected').scrollIntoView({ block: 'nearest' });
});

const saveBookmark = byId('save-bookmark');
saveBookmark.href = `javascript:void open('${location.origin}/%23url='+encodeURIComponent(location.href)+'&title='+encodeURIComponent(document.title),'_blank','noopener')`;
saveBookmark.addEventListener('click', event => {
  event.preventDefault();
  showError(byId('bookmark-dialog'), 'Clicking it here isn\'t enough: drag it onto the bookmarks bar.');
});

const openedAddress = ['/', '/index.html'].includes(location.pathname) ? null : readAddress(location.pathname);

function showMissingName() {
  const name = `/${openedAddress.code}`;
  document.title = `${name} - Piccino`;
  byId('page').hidden = true;
  byId('missing').hidden = false;
  byId('missing-name').textContent = name;
  byId('missing-name').classList.toggle('long', name.length > 12);
}

async function showProblem() {
  const problem = findProblem(openedAddress, links, groups);
  byId('missing-text').textContent = problem.text;
  byId('missing-form').hidden = !problem.canCreate;

  if (problem.canCreate) {
    const { name } = await api.findSimilar(openedAddress.code).catch(() => ({ name: null }));
    problem.link = links.find(link => link.code === name);
    problem.group = groups.find(group => group.name === name);
    problem.heading = 'Did you mean?';
    if (problem.link?.acceptsExtra && openedAddress.extra) {
      problem.href = `/${name}/${openedAddress.extra}${location.search}`;
    }
  }
  if (problem.fix) {
    problem.onFix = () => submit(byId('missing-link'), byId('missing-open'), async () => {
      const value = problem.fix === 'acceptsExtra' ? true : null;
      await api.updateLink(problem.link.id, { ...problem.link, tagId: problem.link.tag?.id, [problem.fix]: value });
      location.reload();
    });
  }

  const hasMatch = Boolean(problem.link || problem.group);
  byId('missing-link').hidden = !hasMatch;
  byId('missing-label').textContent = `${hasMatch ? 'Or create' : 'Create'} /${openedAddress.code}`;
  if (hasMatch) {
    byId('missing-heading').textContent = problem.heading;
    byId('missing-row').replaceChildren(...suggestedRow(problem));
  }
  byId(hasMatch ? 'missing-open' : 'missing-address').focus();
}

byId('missing-form').addEventListener('submit', event => {
  event.preventDefault();
  submit(event.currentTarget, event.submitter, async () => {
    const text = byId('missing-address').value.trim();
    const targetUrl = text && toAddress(text);
    const { title } = await api.suggestLink(targetUrl).catch(() => ({ title: '' }));
    const link = await api.createLink({ targetUrl, code: openedAddress.code, title });
    history.replaceState(null, '', '/');
    document.title = 'Piccino';
    byId('missing').hidden = true;
    byId('page').hidden = false;
    selectedId = link.id;
    await refresh();
    document.querySelector('.link.selected').scrollIntoView({ block: 'nearest' });
    showToast(`Link /${link.code} saved`);
  });
});

function openSharedPage() {
  const page = new URLSearchParams(location.hash.slice(1));
  if (!page.has('url') && !page.has('group')) {
    return;
  }

  history.replaceState(null, '', location.pathname);
  document.querySelector('dialog[open]')?.close();
  if (page.has('group')) {
    section = `group-${page.get('group')}`;
    openGroup(Number(page.get('group')));
    return;
  }
  if (/^https?:\/\//i.test(page.get('url')) && URL.canParse(page.get('url'))) {
    startNewLink({ address: page.get('url'), title: (page.get('title') ?? '').trim().slice(0, 200) });
  } else {
    showToast('Only http and https addresses can be saved', true);
  }
}

byId('stop').addEventListener('click', () => askToConfirm({
  title: 'Stop Piccino?',
  text: 'Short names will stop working until you open it again.',
  button: 'Stop',
  run: async () => {
    await api.turnOff();
    byId('delete-title').textContent = 'Piccino has stopped';
    byId('delete-text').textContent = 'You can close this window.';
    deleteDialog.querySelector('.actions').hidden = true;
    window.close();
  }
}));

const systemDark = matchMedia('(prefers-color-scheme: dark)');
const themes = [{ value: null, label: 'System' }, { value: 'light', label: 'Light' }, { value: 'dark', label: 'Dark' }];
const currentTheme = () => themes.find(theme => theme.value === localStorage.getItem('theme'));

function renderTheme() {
  const dark = document.documentElement.dataset.theme === 'dark';
  const button = byId('theme-toggle');
  button.title = button.ariaLabel = dark ? 'Light theme' : 'Dark theme';
  byId('choose-theme').replaceChildren(icon('theme'), currentTheme().label);
  byId('choose-theme').ariaLabel = `Theme: ${currentTheme().label}`;
}

function changeTheme(value) {
  if (value) {
    localStorage.setItem('theme', value);
  } else {
    localStorage.removeItem('theme');
  }
  document.documentElement.dataset.theme = value ?? (systemDark.matches ? 'dark' : 'light');
  renderTheme();
}

byId('theme-toggle').addEventListener('click', () =>
  changeTheme(document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark'));

byId('choose-theme').addEventListener('click', event => showMenu(event.currentTarget, themes.map(theme => ({
  label: theme.label,
  checked: theme === currentTheme(),
  run: () => changeTheme(theme.value)
}))));

systemDark.addEventListener('change', () => changeTheme(localStorage.getItem('theme')));

matchMedia('(min-width: 960px)').addEventListener('change', () => sidebar.hidePopover());

document.querySelectorAll('.host').forEach(host => { host.textContent = `${location.host}/`; });
addEventListener('scroll', event => {
  if (event.target !== menu) {
    menu.hidePopover();
  }
}, { passive: true, capture: true });
addEventListener('resize', () => menu.hidePopover());
addEventListener('focus', () => {
  if (!document.querySelector('dialog[open], :popover-open')) {
    refresh();
  }
});

renderTheme();
if (!matchMedia('(pointer: coarse)').matches) {
  commandText.focus();
}
if (openedAddress) {
  showMissingName();
  refresh().then(showProblem);
} else {
  refresh().then(openSharedPage);
}
addEventListener('hashchange', openSharedPage);
api.canCreateShortcut().then(canCreate => { canAddToDesktop = canCreate; renderSettings(); }, () => {});
api.getHotkey().then(value => { hotkey = value.keys; renderSettings(); }, () => {});
api.getStartup().then(value => { startup = value; renderSettings(); }, () => {});
