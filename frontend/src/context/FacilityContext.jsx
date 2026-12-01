import { createContext, useCallback, useContext, useEffect, useState } from 'react';
import api from '../api/client';
import { useAuth } from './AuthContext';

const FacilityContext = createContext(null);
export const useFacility = () => useContext(FacilityContext);
const PLANT_STORAGE_KEY = 'musashi_selected_plant_v1';

/** Menyimpan warehouse/facility yang sedang dipilih. Semua halaman memfilter data dengan warehouseId ini. */
export function FacilityProvider({ children }) {
  const { user } = useAuth();
  const [plants, setPlants] = useState([]);
  const [warehouses, setWarehouses] = useState([]);
  const [warehouseId, setWarehouseId] = useState(() => localStorage.getItem('wms_warehouse') || '');
  const [plantId, setPlantId] = useState(() => localStorage.getItem(PLANT_STORAGE_KEY) || '');
  const [ready, setReady] = useState(false);

  const reload = useCallback(async () => {
    const [{ data: plantData }, { data: warehouseData }] = await Promise.all([
      api.get('/plants/', { params: { page_size: 200 } }),
      api.get('/warehouses/', { params: { page_size: 200, is_active: true } }),
    ]);
    const nextPlants = plantData.results;
    const nextWarehouses = warehouseData.results;
    const savedWarehouseId = localStorage.getItem('wms_warehouse') || '';
    const savedPlantId = localStorage.getItem(PLANT_STORAGE_KEY) || '';
    const savedWarehouse = nextWarehouses.find((w) => String(w.id) === savedWarehouseId);
    const savedPlant = nextPlants.find((p) => String(p.id) === savedPlantId);
    const nextPlantId = savedPlant?.id ?? savedWarehouse?.plant ?? nextPlants[0]?.id ?? '';
    const warehousesForPlant = nextPlantId
      ? nextWarehouses.filter((w) => String(w.plant) === String(nextPlantId))
      : nextWarehouses;
    const nextWarehouse = warehousesForPlant.find((w) => String(w.id) === String(warehouseId))
      || warehousesForPlant[0]
      || (!nextPlantId ? nextWarehouses[0] : null);
    const nextWarehouseId = nextWarehouse ? String(nextWarehouse.id) : '';

    setPlants(nextPlants);
    setWarehouses(nextWarehouses);
    setPlantId(String(nextPlantId));
    setWarehouseId(nextWarehouseId);
    localStorage.setItem(PLANT_STORAGE_KEY, String(nextPlantId));
    localStorage.setItem('wms_warehouse', nextWarehouseId);
    setReady(true);
  }, []);

  useEffect(() => {
    if (user) reload().catch(() => setReady(true));
  }, [user, reload]);

  const select = (id) => {
    const nextWarehouse = warehouses.find((w) => String(w.id) === String(id));
    const nextPlantId = String(nextWarehouse?.plant || '');
    localStorage.setItem('wms_warehouse', String(id));
    localStorage.setItem(PLANT_STORAGE_KEY, nextPlantId);
    setWarehouseId(String(id));
    setPlantId(nextPlantId);
    return nextWarehouse;
  };

  const selectPlant = (id) => {
    const nextPlantId = String(id || '');
    const warehousesForPlant = nextPlantId
      ? warehouses.filter((w) => String(w.plant) === nextPlantId)
      : warehouses;
    const nextWarehouse = warehousesForPlant.find((w) => String(w.id) === String(warehouseId))
      || warehousesForPlant[0];
    const nextWarehouseId = nextWarehouse ? String(nextWarehouse.id) : '';
    localStorage.setItem(PLANT_STORAGE_KEY, nextPlantId);
    localStorage.setItem('wms_warehouse', nextWarehouseId);
    setPlantId(nextPlantId);
    setWarehouseId(nextWarehouseId);
    return nextWarehouse;
  };

  const current = warehouses.find((w) => String(w.id) === String(warehouseId)) || null;
  const currentPlant = plants.find((p) => String(p.id) === String(plantId)) || null;

  return (
    <FacilityContext.Provider value={{ plants, plantId, currentPlant, warehouses, warehouseId, current, select, selectPlant, reload, ready }}>
      {children}
    </FacilityContext.Provider>
  );
}
