using UnityEngine;

// Магазин: предмет, в котором лежат патроны. Заряжается перетаскиванием
// патрона на иконку магазина, разгружается через контекстное меню.
// Содержимое хранится в ItemState.containerItems (снимки ItemStateData).
[CreateAssetMenu(fileName = "New Magazine", menuName = "Inventory/Magazine Data")]
public class MagazineData : ItemData
{
    [Header("Магазин")]
    [Tooltip("Ёмкость магазина в патронах")]
    public int ammoCapacity = 30;
    [Tooltip("Принимаемый калибр, например 7.62x39")]
    public string caliber;
}
