import { useEffect, useMemo, useState } from 'react';
import { Loader2, RefreshCw } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { DataTable, FormSelect, Pagination, Spinner } from './ui';

function renderValue(value) {
  if (value === null || value === undefined || value === '') return '-';
  if (typeof value === 'boolean') return value ? 'true' : 'false';
  if (typeof value === 'object') return JSON.stringify(value);
  return String(value);
}

export default function ExternalApiTables({
  title,
  localCollection,
  localPage = 1,
  localPageSize = 10,
  onLocalPageChange,
  onCollectionsLoaded,
  onSelectionChange,
  renderLocalActions,
  search = '',
}) {
  const [collections, setCollections] = useState([]);
  const [loading, setLoading] = useState(true);
  const [reloading, setReloading] = useState(false);
  const [error, setError] = useState('');
  const [selectedCollection, setSelectedCollection] = useState('');

  useEffect(() => {
    let active = true;
    api.get('/external-data/collections/')
      .then(({ data }) => {
        if (!active) return;
        const nextCollections = data.collections || [];
        setCollections(nextCollections);
        onCollectionsLoaded?.(nextCollections);
        setSelectedCollection((current) => (
          nextCollections.some((item) => item.name.toLowerCase() === current.toLowerCase())
            ? current
            : nextCollections.find((item) => item.name.toLowerCase() === 'product')?.name
              || nextCollections[0]?.name
              || localCollection?.name
              || ''
        ));
        setError(data.error || '');
      })
      .catch((err) => {
        if (active) {
          setError(errMsg(err));
          setSelectedCollection((current) => current || localCollection?.name || '');
        }
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [localCollection?.name, onCollectionsLoaded]);

  const allCollections = useMemo(
    () => localCollection
      ? [...collections, { ...localCollection, isLocal: true }]
      : collections,
    [collections, localCollection]
  );
  const selected = useMemo(
    () => allCollections.find((collection) => collection.name === selectedCollection),
    [allCollections, selectedCollection]
  );

  const reload = async () => {
    setReloading(true);
    setError('');
    try {
      const { data: result } = await api.post('/external-data/reload/');
      const { data } = await api.get('/external-data/collections/');
      const nextCollections = data.collections || [];
      setCollections(nextCollections);
      onCollectionsLoaded?.(nextCollections);
      setSelectedCollection((current) => (
        nextCollections.some((item) => item.name.toLowerCase() === current.toLowerCase())
          ? current
          : nextCollections.find((item) => item.name.toLowerCase() === 'product')?.name
            || nextCollections[0]?.name
            || localCollection?.name
            || ''
      ));
      setError(data.error || result.error || '');
      notifyChange();
    } catch (err) {
      setError(errMsg(err));
    } finally {
      setReloading(false);
    }
  };

  useEffect(() => {
    onSelectionChange?.(selected || null);
  }, [selected, onSelectionChange]);

  if (loading) {
    return <div className="flex justify-center p-8"><Spinner /></div>;
  }

  return (
    <>
      <div className="border-b border-ink-line p-4">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 className="font-semibold">{title}</h2>
            <p className="mt-1 text-sm text-ink-soft">
              Pilih collection API atau aset tersimpan. Field data API mengikuti nama aslinya.
            </p>
          </div>
          <button type="button" className="btn-outline" onClick={reload} disabled={reloading}>
            {reloading ? <Loader2 size={16} className="animate-spin" /> : <RefreshCw size={16} />}
            {reloading ? 'Memuat ulang...' : 'Muat ulang API'}
          </button>
        </div>
        {allCollections.length > 0 && (
          <div className="mt-4 max-w-sm">
            <FormSelect
              label="Pilih tabel"
              value={selectedCollection}
              onChange={(event) => setSelectedCollection(event.target.value)}
              options={allCollections.map((collection) => ({
                value: collection.name,
                label: `${collection.name} (${collection.count})`,
              }))}
            />
          </div>
        )}
      </div>
      {error && (
        <p className="m-4 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-800 dark:border-amber-900/50 dark:bg-amber-950/30 dark:text-amber-200">
          {error}
        </p>
      )}
      {!selected ? (
        <p className="p-6 text-sm text-ink-muted">Belum ada data API yang berhasil dimuat. Periksa koneksi backend dan URL API.</p>
      ) : (
        (() => {
          const matchingRows = search.trim()
            ? selected.rows.filter((row) => JSON.stringify(row).toLowerCase().includes(search.trim().toLowerCase()))
            : selected.rows;
          const rows = matchingRows.map((row, index) => ({ ...row, __external_row_key: index }));
          const columns = selected.columns.map((column) => (
            typeof column === 'string'
              ? {
                  key: `external_${selected.name}_${column}`,
                  header: column,
                  render: (row) => (
                    <span className="whitespace-nowrap" title={renderValue(row[column])}>
                      {renderValue(row[column])}
                    </span>
                  ),
                }
              : column
          ));
          if (selected.isLocal && renderLocalActions) {
            columns.push({
              key: '__local_actions__',
              header: 'Action',
              className: 'text-right whitespace-nowrap',
              render: renderLocalActions,
            });
          }
          return (
            <>
              <div className="overflow-x-auto">
                <DataTable
                  columns={columns}
                  rows={rows}
                  rowKey="__external_row_key"
                  empty={`Collection ${selected.name} tidak memiliki data.`}
                />
              </div>
              {selected.isLocal && onLocalPageChange && (
                <Pagination
                  page={localPage}
                  pageSize={localPageSize}
                  count={selected.count}
                  onChange={onLocalPageChange}
                />
              )}
            </>
          );
        })()
      )}
    </>
  );
}
