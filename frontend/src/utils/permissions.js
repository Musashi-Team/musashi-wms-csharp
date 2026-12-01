// Cermin dari accounts/permissions.py di backend. Backend tetap menjadi penentu akhir.
const SUPER = 'super_admin';
const WH = 'warehouse_admin';
const STAFF = 'warehouse_staff';

export const ROLE_LABELS = {
  [SUPER]: 'Super Admin',
  [WH]: 'Warehouse Admin',
  [STAFF]: 'Staff Warehouse',
};

export const PERMS = {
  users: [SUPER],
  warehouses: [SUPER, WH],
  assets: [SUPER, WH, STAFF],
  assetDelete: [SUPER, WH],
  preOrders: [SUPER, WH, STAFF],
  preOrderCreate: [SUPER, WH, STAFF],
  preOrderUpdate: [SUPER, WH],
  preOrderApprove: [SUPER],
  stockRequests: [SUPER, WH, STAFF],
  purchaseRequests: [SUPER, WH],
  maintenance: [SUPER, WH, STAFF],
  maintenanceComplete: [SUPER, WH, STAFF],
  inventory: [SUPER, WH, STAFF],
};

export const can = (user, key) => !!user && PERMS[key]?.includes(user.role);