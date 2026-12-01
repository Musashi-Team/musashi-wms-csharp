export const READONLY_OR_SYSTEM_KEYS = new Set([
  'id',
  'created_at',
  'updated_at',
  'createdAt',
  'updatedAt',
  'category_name',
  'warehouse_name',
  'plant',
  'plant_name',
  'zone',
  'zone_name',
  'condition_display',
  'status_display',
]);

export function formatFieldLabel(key) {
  return String(key || '')
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/[_-]+/g, ' ')
    .replace(/\b\w/g, (c) => c.toUpperCase());
}

export function collectApiKeys(rows) {
  if (!Array.isArray(rows) || rows.length === 0) return [];
  const seen = new Set();
  const keys = [];
  for (const row of rows) {
    if (!row || typeof row !== 'object' || Array.isArray(row)) continue;
    for (const key of Object.keys(row)) {
      if (!seen.has(key)) {
        seen.add(key);
        keys.push(key);
      }
    }
  }
  return keys;
}

export function getEditableApiFields(apiKeys, source = {}) {
  return apiKeys.filter((key) => {
    if (!key || key === '__action_col__' || READONLY_OR_SYSTEM_KEYS.has(key)) return false;
    return !(key in source && typeof source[key] === 'object' && source[key] !== null);
  });
}
