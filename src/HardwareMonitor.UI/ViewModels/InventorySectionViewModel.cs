using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.UI.ViewModels;

public sealed class InventoryItemViewModel
{
    public InventoryItemViewModel(InventoryItem item)
    {
        Label = item.Label;
        Value = item.Value;
    }

    public string Label { get; }
    public string Value { get; }
}

public sealed class InventorySectionViewModel
{
    public InventorySectionViewModel(InventorySection section)
    {
        Title = section.Title;
        Note = section.Note ?? string.Empty;
        HasNote = !string.IsNullOrWhiteSpace(section.Note);
        Items = section.Items.Select(item => new InventoryItemViewModel(item)).ToList();
    }

    public string Title { get; }
    public string Note { get; }
    public bool HasNote { get; }
    public IReadOnlyList<InventoryItemViewModel> Items { get; }
}
