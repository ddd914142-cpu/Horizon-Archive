using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;

namespace HorizonArchive;

public partial class MainWindow : Window
{
    private ICollectionView? view;
    private ICollectionView? garageView;
    private List<Car> cars = new();
    private List<GarageReader.GarageEntry> garage = new();
    private bool stateWritable = true;
    private bool updatingOwned;
    private Dictionary<string, bool> ownedOverrides = new(StringComparer.Ordinal);

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Data", "cars.json");
            cars = JsonSerializer.Deserialize<List<Car>>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            foreach (var car in cars)
            {
                if (car.Year == 0 && car.Name.Length > 5 && int.TryParse(car.Name[..4], out var year)) car.Year = year;
                if (string.IsNullOrEmpty(car.Model)) car.Model = car.Year != 0 && car.Name.Length > 5 ? car.Name[5..] : car.Name;
            }
            Fill(MakeFilter, "Все марки", cars.Select(c => c.Make));
            Fill(ClassFilter, "Все классы", cars.Select(c => c.Class));
            Fill(TypeFilter, "Все типы", cars.Select(c => c.Type));
            Fill(CountryFilter, "Все страны", cars.Select(c => c.Country));
            Fill(YearFilter, "Все годы", cars.Where(c => c.Year > 0).Select(c => c.Year.ToString()));
            view = CollectionViewSource.GetDefaultView(cars);
            view.Filter = Matches;
            CarsGrid.ItemsSource = view;
            RefreshCount();
            foreach (var car in cars) car.PropertyChanged += OwnedChanged;
            RestoreState();
        }
        catch (Exception ex) { MessageBox.Show($"Не удалось загрузить каталог: {ex.Message}", "Horizon Archive", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private static void Fill(ComboBox box, string all, IEnumerable<string> values)
    {
        box.Items.Add(all);
        foreach (var value in values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().OrderBy(v => v, StringComparer.CurrentCultureIgnoreCase)) box.Items.Add(value);
        box.SelectedIndex = 0;
    }

    private bool Matches(object item)
    {
        if (item is not Car c) return false;
        string query = SearchBox.Text.Trim();
        return (query.Length == 0 || $"{c.Name} {c.Make} {c.Type}".Contains(query, StringComparison.CurrentCultureIgnoreCase))
            && (MakeFilter.SelectedIndex <= 0 || Equals(MakeFilter.SelectedItem, c.Make))
            && (ClassFilter.SelectedIndex <= 0 || Equals(ClassFilter.SelectedItem, c.Class))
            && (TypeFilter.SelectedIndex <= 0 || Equals(TypeFilter.SelectedItem, c.Type))
            && (CountryFilter.SelectedIndex <= 0 || Equals(CountryFilter.SelectedItem, c.Country))
            && (YearFilter.SelectedIndex <= 0 || Equals(YearFilter.SelectedItem, c.Year.ToString()));
    }

    private void FiltersChanged(object sender, RoutedEventArgs e) { view?.Refresh(); if (view is not null) RefreshCount(); }
    private void RefreshCount() => CountText.Text = $"Найдено: {view?.Cast<object>().Count() ?? 0}";

    private async void FindGarageClicked(object sender, RoutedEventArgs e)
    {
        SetImportBusy(true);
        try
        {
            GarageStatus.Text = "Ищу сохранение FH6…";
            var candidates = await Task.Run(GarageDiscovery.FindProfiles);
            if (candidates.Count == 0) { GarageStatus.Text = "Сохранение не найдено. Можно выбрать файл вручную."; return; }
            if (candidates.Count > 1) { GarageStatus.Text = $"Найдено профилей: {candidates.Count}. Выбери нужный файл вручную."; return; }
            await ImportGarage(candidates[0].Path);
        }
        catch (Exception ex) { GarageStatus.Text = $"Ошибка поиска: {ex.Message}"; }
        finally { SetImportBusy(false); }
    }

    private async void ChooseGarageClicked(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Выбери сохранение FH6", Filter = "C_ProfileData|C_ProfileData|Все файлы|*.*", CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return;
        SetImportBusy(true);
        try { await ImportGarage(picker.FileName); }
        catch (Exception ex) { GarageStatus.Text = $"Ошибка импорта: {ex.Message}"; }
        finally { SetImportBusy(false); }
    }

    private async Task ImportGarage(string path)
    {
        GarageStatus.Text = "Читаю копию сохранения и игровую базу…";
        var entries = await Task.Run(() => GarageReader.Read(path, GarageDiscovery.FindGameRoot(), cars));
        garage = entries.ToList();
        ApplyOwned();
        ShowGarage("Импортирован");
        SaveState();
    }

    private void ShowGarage(string action)
    {
        garageView = CollectionViewSource.GetDefaultView(garage);
        garageView.Filter = item => item is GarageReader.GarageEntry c &&
            (string.IsNullOrWhiteSpace(GarageSearch.Text) || c.Name.Contains(GarageSearch.Text.Trim(), StringComparison.CurrentCultureIgnoreCase));
        GarageGrid.ItemsSource = garageView;
        GarageStatus.Text = $"{action}: {garage.Count} экземпляров; совпали с каталогом: {garage.Count(x => x.CatalogName is not null)}.";
    }

    private void RestoreState()
    {
        try
        {
            var state = StateStore.Load();
            if (state is null) return;
            garage = state.Garage;
            if (state.Version == 2) ownedOverrides = new(state.Overrides!, StringComparer.Ordinal);
            else
            {
                var names = state.Owned.ToHashSet(StringComparer.Ordinal);
                var fromGarage = GarageNames();
                // Version 1 had no distinction between manual and imported marks.
                foreach (var name in names.Except(fromGarage)) ownedOverrides[name] = true;
                foreach (var name in fromGarage.Except(names)) ownedOverrides[name] = false;
            }
            ApplyOwned();
            ShowGarage($"Восстановлен гараж от {state.SavedAt.ToLocalTime():g}");
        }
        catch (Exception ex)
        {
            stateWritable = false;
            GarageStatus.Text = $"Не удалось прочитать сохранённое состояние: {ex.Message}. Файл не будет перезаписан.";
            MessageBox.Show(GarageStatus.Text, "Horizon Archive", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private HashSet<string> GarageNames() => garage.Where(x => x.CatalogName is not null).Select(x => x.CatalogName!).ToHashSet(StringComparer.Ordinal);

    private void ApplyOwned()
    {
        var names = GarageNames();
        updatingOwned = true;
        try { foreach (var car in cars) car.Owned = ownedOverrides.TryGetValue(car.Name, out bool manual) ? manual : names.Contains(car.Name); }
        finally { updatingOwned = false; }
    }

    private void OwnedChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (updatingOwned || e.PropertyName != nameof(Car.Owned) || sender is not Car car) return;
        ownedOverrides[car.Name] = car.Owned;
        SaveState();
    }

    private void SaveState()
    {
        if (!stateWritable) { GarageStatus.Text = "Состояние не записано: ошибка чтения предыдущего файла."; return; }
        try { StateStore.Save(new StateStore.State(2, DateTimeOffset.Now, cars.Where(c => c.Owned).Select(c => c.Name).ToList(), garage, ownedOverrides)); }
        catch (Exception ex) { MessageBox.Show($"Не удалось сохранить данные: {ex.Message}", "Horizon Archive", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ImportProgressClicked(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Импорт отметок", Filter = "JSON|*.json|Все файлы|*.*", CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            var names = ProgressJson.ReadNames(File.ReadAllText(picker.FileName));
            if (names.Count == 0) throw new InvalidDataException("В файле нет отметок. Проверь формат JSON.");
            int matched = 0;
            foreach (string name in names)
            {
                var car = cars.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?? cars.FirstOrDefault(c => string.Equals(c.Model, name, StringComparison.OrdinalIgnoreCase));
                ownedOverrides[car?.Name ?? name] = true;
                if (car is not null) matched++;
            }
            ApplyOwned();
            SaveState();
            MessageBox.Show($"Добавлено отметок: {matched}. Не найдено в каталоге: {names.Count - matched}; эти названия сохранены на будущее.", "Horizon Archive");
        }
        catch (Exception ex) { MessageBox.Show($"Не удалось импортировать отметки: {ex.Message}", "Horizon Archive", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ExportProgressClicked(object sender, RoutedEventArgs e)
    {
        var picker = new SaveFileDialog { Title = "Экспорт отметок", Filter = "JSON|*.json", FileName = "horizon-archive-progress.json" };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            var names = cars.Where(c => c.Owned).Select(c => c.Name).Concat(ownedOverrides.Where(x => x.Value && !cars.Any(c => c.Name == x.Key)).Select(x => x.Key)).Distinct().OrderBy(x => x).ToArray();
            File.WriteAllText(picker.FileName, JsonSerializer.Serialize(new { game = "Forza Horizon 6", exportedAt = DateTimeOffset.UtcNow, owned = names }, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { MessageBox.Show($"Не удалось экспортировать отметки: {ex.Message}", "Horizon Archive", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void SetImportBusy(bool busy) { FindGarageButton.IsEnabled = !busy; ChooseGarageButton.IsEnabled = !busy; }
    private void GarageSearchChanged(object sender, TextChangedEventArgs e) => garageView?.Refresh();
    private async void GarageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = GarageGrid.SelectedItem as GarageReader.GarageEntry;
        GarageUpgrades.ItemsSource = selected?.Upgrades;
        CarPreview.Source = null;
        if (selected is null) return;
        var preview = await Task.Run(() => GameImages.Car(selected));
        if (ReferenceEquals(GarageGrid.SelectedItem, selected)) CarPreview.Source = preview;
    }
    private void GarageRowClicked(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source) return;
        var row = ItemsControl.ContainerFromElement(GarageGrid, source) as DataGridRow;
        if (row?.Item is GarageReader.GarageEntry car) new CarDetailsWindow(car) { Owner = this }.ShowDialog();
    }


}
