using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Ћогика размещени€ предмета в сетке: зан€тые €чейки, поворот и позиционирование.
// Ќе управл€ет drag-состо€нием и визуальными эффектами Ч это ItemInstance/ItemView.
public class ItemGridPlacement
{
    private readonly ItemInstance owner;
    private readonly ItemState state;
    private readonly ItemView view;
    private readonly Transform transform;

    private InitializeGrid grid;

    private readonly List<InventoryCell> occupiedCells = new List<InventoryCell>();
    private readonly List<InventoryCell> savedOccupiedCells = new List<InventoryCell>();

    private bool isRotated;
    private bool startRotated;

    public ItemGridPlacement(ItemInstance owner, ItemState state, ItemView view)
    {
        this.owner = owner;
        this.state = state;
        this.view = view;
        transform = owner.transform;
    }

    public bool IsRotated => isRotated;

    public void BindGrid(InitializeGrid value)
    {
        grid = value;
    }

    // «апоминает состо€ние перед drag: поворот и зан€тые €чейки дл€ возврата.
    public void CaptureStartState()
    {
        startRotated = isRotated;
        savedOccupiedCells.Clear();
        if (occupiedCells.Count > 0) savedOccupiedCells.AddRange(occupiedCells);
    }

    public void ReleaseCells()
    {
        if (occupiedCells.Count == 0) return;

        ItemPlacementValidator.FreeCells(occupiedCells);
        occupiedCells.Clear();
    }

    // ¬озвращает зан€тие €чеек, которые предмет занимал до перетаскивани€.
    public void RestoreSavedCells()
    {
        if (savedOccupiedCells.Count == 0) return;

        occupiedCells.Clear();
        occupiedCells.AddRange(savedOccupiedCells);
        ItemPlacementValidator.OccupyCells(occupiedCells, owner.gameObject);
        savedOccupiedCells.Clear();
    }

    public bool CanPlaceInGrid(GameObject targetCell, InventoryGrid filter)
    {
        if (state == null || state.data == null || grid == null) return false;

        PlacementData placementData;
        if (ItemPlacementValidator.CanPlaceItem(targetCell, grid, filter, state.data, out placementData))
            return true;
        if (ItemPlacementValidator.TryFindNearbyPosition(targetCell, grid, filter, state.data, out placementData))
            return true;

        return false;
    }

    public void PlaceInGrid(GameObject targetCell)
    {
        if (targetCell == null || state == null || state.data == null || grid == null) return;

        InventoryGrid filter = InventoryGrid.FindInParents(targetCell.transform);
        if (filter == null) return;

        PlacementData placementData;
        if (ItemPlacementValidator.CanPlaceItem(targetCell, grid, filter, state.data, out placementData) ||
            ItemPlacementValidator.TryFindNearbyPosition(targetCell, grid, filter, state.data, out placementData))
        {
            ExecutePlacement(placementData);
        }
    }

    public void RequestRotate()
    {
        isRotated = !isRotated;

        float targetAngle = isRotated ? -90f : 0f;
        Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetAngle);

        if (view != null) view.SmoothRotateTo(targetRotation);
        else transform.localRotation = targetRotation;

        RotateGridCells();
    }

    // ¬озвращает поворот к состо€нию начала drag.
    public void RestoreStartRotation()
    {
        if (isRotated != startRotated) RequestRotate();
    }

    // –аньше компенсировал смещение чЄтных предметов; теперь позици€
    // вычисл€етс€ по центру блока €чеек, компенсаци€ не нужна.
    public void ApplyReturnOffset()
    {
    }

    // ¬озвращает центр блока €чеек, которые занимает предмет.
    public bool TryGetOccupiedCellsCenter(out Vector3 center)
    {
        center = Vector3.zero;
        if (occupiedCells.Count == 0) return false;

        bool hasCell = false;
        float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;

        foreach (InventoryCell cell in occupiedCells)
        {
            if (cell == null) continue;

            // ¬ неактивной сетке localPosition €чеек ещЄ нулевой Ч считаем по сетке.
            Vector3 cellPosition = cell.transform.localPosition;
            InitializeGrid cellGrid = InitializeGrid.FindInParents(cell.transform);
            if (cellGrid != null) cellPosition = cellGrid.GetCellLocalPosition(cell.gridSize);

            if (!hasCell)
            {
                minX = maxX = cellPosition.x;
                minY = maxY = cellPosition.y;
                hasCell = true;
            }
            else
            {
                if (cellPosition.x < minX) minX = cellPosition.x;
                if (cellPosition.x > maxX) maxX = cellPosition.x;
                if (cellPosition.y < minY) minY = cellPosition.y;
                if (cellPosition.y > maxY) maxY = cellPosition.y;
            }
        }

        if (!hasCell) return false;

        center = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f);
        return true;
    }

    private void ExecutePlacement(PlacementData placementData)
    {
        RectTransform rect = transform as RectTransform;
        Vector2 savedSize = rect != null ? rect.sizeDelta : Vector2.zero;
        Vector3 savedScale = transform.localScale;
        Vector2 savedAnchorMin = rect != null ? rect.anchorMin : Vector2.zero;
        Vector2 savedAnchorMax = rect != null ? rect.anchorMax : Vector2.zero;
        Vector2 savedPivot = rect != null ? rect.pivot : Vector2.zero;

        LayoutElement layoutEl = owner.GetComponent<LayoutElement>();
        if (layoutEl == null) layoutEl = owner.gameObject.AddComponent<LayoutElement>();
        layoutEl.ignoreLayout = true;
        if (rect != null)
        {
            layoutEl.preferredWidth = savedSize.x;
            layoutEl.preferredHeight = savedSize.y;
        }

        Transform targetParent = placementData.inventoryInit.transform;
        transform.SetParent(targetParent, true);
        if (rect != null) rect.sizeDelta = savedSize;

        // —тавим предмет точно в центр занимаемого блока €чеек Ч работает
        // дл€ любого размера, ориентации и поворота без эвристик ±25.
        Vector3 targetLocalPos = ComputeTargetCenter(placementData);

        if (rect != null)
        {
            rect.anchorMin = savedAnchorMin;
            rect.anchorMax = savedAnchorMax;
            rect.pivot = savedPivot;
            rect.sizeDelta = savedSize;
        }
        transform.localScale = savedScale;

        if (view != null) view.SmoothMoveTo(targetLocalPos);
        else transform.localPosition = targetLocalPos;

        occupiedCells.Clear();
        occupiedCells.AddRange(placementData.targetGrids);
        ItemPlacementValidator.OccupyCells(occupiedCells, owner.gameObject);
        savedOccupiedCells.Clear();
    }

    // ÷ентр блока €чеек, которые занимает предмет, в локальных координатах сетки.
    private Vector3 ComputeTargetCenter(PlacementData placementData)
    {
        if (placementData == null || placementData.inventoryInit == null
            || placementData.targetGrids == null || placementData.targetGrids.Count == 0)
            return transform.localPosition;

        float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;
        bool has = false;

        foreach (InventoryCell cell in placementData.targetGrids)
        {
            if (cell == null) continue;

            Vector3 p = placementData.inventoryInit.GetCellLocalPosition(cell.gridSize);
            if (!has)
            {
                minX = maxX = p.x;
                minY = maxY = p.y;
                has = true;
            }
            else
            {
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.y > maxY) maxY = p.y;
            }
        }

        if (!has) return transform.localPosition;
        return new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f);
    }

    private void RotateGridCells()
    {
        if (grid == null || state == null || state.data == null) return;

        int width = state.data.size.x;
        int height = state.data.size.y;

        for (int i = 0; i < grid.listGrid.Count; i++)
        {
            InventoryCell cell = grid.listGrid[i].GetComponent<InventoryCell>();
            if (cell == null) continue;

            int baseX = i / height;
            int baseY = i % height;

            if (isRotated) cell.gridSize = new Vector2Int(baseY, width - 1 - baseX);
            else cell.gridSize = new Vector2Int(baseX, baseY);
        }
    }
}
