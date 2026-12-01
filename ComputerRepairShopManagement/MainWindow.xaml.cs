using ComputerRepairShopManagement.Components;
using ComputerRepairShopManagement.Components.Enums;
using ComputerRepairShopManagement.Components.models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace ComputerRepairShopManagement
{
    /// <summary>
    /// Row shown in the Customers DataGrid and in the repair Customer ComboBox.
    /// Property names match the bindings in MainWindow.xaml.
    /// </summary>
    public class CustomerRow
    {
        public int CustomerID { get; set; }
        public string FullName { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public int TotalRepairs { get; set; }
    }

    /// <summary>
    /// Row shown in the Repair Requests DataGrid.
    /// Property names match the bindings in MainWindow.xaml.
    /// </summary>
    public class RepairRow
    {
        public int RepairID { get; set; }
        public int CustomerID { get; set; }
        public string CustomerName { get; set; } = "";
        public string DeviceType { get; set; } = "";
        public string ProblemDescription { get; set; } = "";
        public DateTime? RepairDate { get; set; }
        public string Status { get; set; } = "";
        public decimal ServiceCost { get; set; }

        // keep the original object so the invoice can be generated from it
        public RepairRequest Source { get; set; } = new RepairRequest();
    }

    public partial class MainWindow : Window
    {
        private const double TitleBarHeight = 66;

        private List<Customer> _customers = new List<Customer>();
        private List<RepairRequest> _repairs = new List<RepairRequest>();

        private List<CustomerRow> _customerRows = new List<CustomerRow>();
        private List<RepairRow> _repairRows = new List<RepairRow>();

        // remembers which nav button was active so "Exit" can go back to it if cancelled
        private RadioButton? _lastNav;

        public MainWindow()
        {
            InitializeComponent();

            // WindowStyle="None" removes the normal title bar, so dragging is handled here
            MouseLeftButtonDown += Window_MouseLeftButtonDown;
            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // stop a maximized borderless window from covering the taskbar
            MaxHeight = SystemParameters.MaximizedPrimaryScreenHeight;

            _lastNav = NavCustomers;
            ShowSection(NavCustomers);
            LoadAllData();
            ClearCustomerForm();
            ClearRepairForm();
        }

        // =====================================================================
        // Data loading
        // =====================================================================

        private void LoadAllData()
        {
            _customers = Backend.SELECT_FROM_CUSTOMER().customers;
            _repairs = Backend.SELECT_FROM_REPAIRE_REQUEST().request;

            var repairCounts = _repairs
                .Where(r => r.CustomerID.HasValue)
                .GroupBy(r => r.CustomerID!.Value)
                .ToDictionary(g => g.Key, g => g.Count());

            _customerRows = _customers
                .Where(c => c.CustomerId.HasValue)
                .Select(c => new CustomerRow
                {
                    CustomerID = c.CustomerId!.Value,
                    FullName = c.FullName ?? "",
                    Phone = c.PhoneNumber ?? "",
                    Email = c.email ?? "",
                    TotalRepairs = repairCounts.TryGetValue(c.CustomerId!.Value, out int n) ? n : 0
                })
                .ToList();

            var namesById = _customerRows.ToDictionary(c => c.CustomerID, c => c.FullName);

            _repairRows = _repairs
                .Where(r => r.RepairID.HasValue)
                .Select(r => new RepairRow
                {
                    RepairID = r.RepairID!.Value,
                    CustomerID = r.CustomerID ?? 0,
                    CustomerName = r.CustomerID.HasValue && namesById.TryGetValue(r.CustomerID.Value, out var name) ? name : "",
                    DeviceType = NormalizeDeviceType(r.DeviceType),
                    ProblemDescription = r.ProblemDescription ?? "",
                    RepairDate = r.RepairDate,
                    Status = NormalizeStatus(r.Status),
                    ServiceCost = r.ServiceCost ?? 0m,
                    Source = r
                })
                .ToList();

            ApplyCustomerSearch();
            DgRepairs.ItemsSource = _repairRows;

            // refresh the customer dropdown on the repair screen, keeping the current choice
            object? selectedId = CmbRepairCustomer.SelectedValue;
            CmbRepairCustomer.ItemsSource = _customerRows.OrderBy(c => c.FullName).ToList();
            if (selectedId != null)
                CmbRepairCustomer.SelectedValue = selectedId;
        }

        private void ApplyCustomerSearch()
        {
            string term = TxtCustomerSearch.Text.Trim();

            if (string.IsNullOrEmpty(term))
            {
                DgCustomers.ItemsSource = _customerRows;
                return;
            }

            DgCustomers.ItemsSource = _customerRows.Where(c =>
                    c.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    c.Phone.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    c.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    c.CustomerID.ToString() == term)
                .ToList();
        }

        // =====================================================================
        // Title bar buttons + dragging
        // =====================================================================

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // only drag from the blue title bar, and never when a button was clicked
            if (e.GetPosition(this).Y > TitleBarHeight || IsInsideButton(e.OriginalSource as DependencyObject))
                return;

            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                return;
            }

            DragMove();
        }

        private static bool IsInsideButton(DependencyObject? element)
        {
            while (element != null)
            {
                if (element is ButtonBase)
                    return true;
                element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
            }
            return false;
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            ToggleMaximize();
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void BtnCloseWindow_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        // =====================================================================
        // Left navigation
        // =====================================================================

        private void NavSection_Checked(object sender, RoutedEventArgs e)
        {
            // Checked fires during InitializeComponent (NavCustomers has IsChecked="True")
            // before the views exist, so ignore it until the window is built
            if (CustomersView == null || RepairRequestsView == null)
                return;

            if (sender is RadioButton nav)
            {
                _lastNav = nav;
                ShowSection(nav);
            }
        }

        private void ShowSection(RadioButton nav)
        {
            bool showRepairs = nav == NavRepairRequests;
            CustomersView.Visibility = showRepairs ? Visibility.Collapsed : Visibility.Visible;
            RepairRequestsView.Visibility = showRepairs ? Visibility.Visible : Visibility.Collapsed;
        }

        private void NavGenerateInvoice_Click(object sender, RoutedEventArgs e)
        {
            // invoices are made from a repair, so jump to the repair screen
            NavRepairRequests.IsChecked = true;

            if (DgRepairs.SelectedItem is RepairRow)
            {
                GenerateInvoiceForSelectedRepair();
            }
            else
            {
                MessageBox.Show("Select a repair request in the list, then click \"Generate Invoice\".",
                    "Generate Invoice", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void NavExit_Click(object sender, RoutedEventArgs e)
        {
            var answer = MessageBox.Show("Are you sure you want to exit?", "Exit",
                MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (answer == MessageBoxResult.Yes)
            {
                Close();
                return;
            }

            // put the highlight back on the section the user was on
            (_lastNav ?? NavCustomers).IsChecked = true;
        }

        // =====================================================================
        // Customers
        // =====================================================================

        private void BtnAddCustomer_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateCustomerForm(out string name, out string phone, out string email))
                return;

            Backend.INSERT_INTO_CUSTOMER(name, phone, email);

            LoadAllData();
            ClearCustomerForm();
            MessageBox.Show($"Customer \"{name}\" was added.", "Customer Added",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnUpdateCustomer_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetSelectedCustomerId(out int id))
                return;

            if (!ValidateCustomerForm(out string name, out string phone, out string email))
                return;

            Backend.UPDATE_CUSTOMER_DETAILS(id, name, phone, email);

            LoadAllData();
            SelectCustomerInGrid(id);
            MessageBox.Show($"Customer #{id} was updated.", "Customer Updated",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnDeleteCustomer_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetSelectedCustomerId(out int id))
                return;

            var answer = MessageBox.Show($"Delete customer #{id} ({TxtCustomerFullName.Text})?",
                "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes)
                return;

            try
            {
                Backend.DELETE_CUSTOMER_WHERE_CUSTOMER_ID(id);
            }
            catch (Exception)
            {
                // Backend already shows a message when the customer still has repairs;
                // this also stops a database error from crashing the app
                return;
            }

            LoadAllData();
            ClearCustomerForm();
        }

        private void BtnClearCustomer_Click(object sender, RoutedEventArgs e)
        {
            ClearCustomerForm();
        }

        private void TxtCustomerSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyCustomerSearch();
        }

        private void DgCustomers_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DgCustomers.SelectedItem is not CustomerRow row)
                return;

            TxtCustomerId.Text = row.CustomerID.ToString();
            TxtCustomerFullName.Text = row.FullName;
            TxtCustomerPhone.Text = row.Phone;
            TxtCustomerEmail.Text = row.Email;
        }

        private void ClearCustomerForm()
        {
            DgCustomers.SelectedItem = null;
            TxtCustomerId.Text = "(auto)";
            TxtCustomerFullName.Clear();
            TxtCustomerPhone.Clear();
            TxtCustomerEmail.Clear();
            TxtCustomerFullName.Focus();
        }

        private bool TryGetSelectedCustomerId(out int id)
        {
            if (int.TryParse(TxtCustomerId.Text, out id))
                return true;

            MessageBox.Show("Select a customer from the list first.", "No Customer Selected",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        private bool ValidateCustomerForm(out string name, out string phone, out string email)
        {
            name = TxtCustomerFullName.Text.Trim();
            phone = TxtCustomerPhone.Text.Trim();
            email = TxtCustomerEmail.Text.Trim();

            if (name.Length == 0)
                return Invalid("Full name is required.", TxtCustomerFullName);

            if (phone.Length == 0)
                return Invalid("Phone number is required.", TxtCustomerPhone);

            // digits plus common separators, at least 7 digits
            if (!Regex.IsMatch(phone, @"^[0-9+()\-.\s]+$") || phone.Count(char.IsDigit) < 7)
                return Invalid("Enter a valid phone number (e.g. 514-555-0101).", TxtCustomerPhone);

            if (email.Length == 0)
                return Invalid("Email is required.", TxtCustomerEmail);

            if (email.Length > 0 && !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                return Invalid("Enter a valid email address (e.g. name@example.com).", TxtCustomerEmail);

            return true;
        }

        private void SelectCustomerInGrid(int id)
        {
            var row = (DgCustomers.ItemsSource as IEnumerable<CustomerRow>)?.FirstOrDefault(c => c.CustomerID == id);
            if (row != null)
            {
                DgCustomers.SelectedItem = row;
                DgCustomers.ScrollIntoView(row);
            }
        }

        // =====================================================================
        // Repair requests
        // =====================================================================

        private void CmbRepairCustomer_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbRepairCustomer.SelectedItem is CustomerRow c)
            {
                TxtRepairCustomerId.Text = c.CustomerID.ToString();
                TxtRepairCustomerPhone.Text = c.Phone;
                TxtRepairCustomerEmail.Text = c.Email;
            }
            else
            {
                TxtRepairCustomerId.Clear();
                TxtRepairCustomerPhone.Clear();
                TxtRepairCustomerEmail.Clear();
            }
        }

        private void BtnAddRepair_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateRepairForm(out int customerId, out DeviceType type, out string problem,
                                    out DateTime date, out Status status, out decimal cost))
                return;

            Backend.INSERT_INTO_REPAIR_REQUEST(customerId, type, problem, date, status, cost);

            LoadAllData();
            ClearRepairForm();
            MessageBox.Show("Repair request was added.", "Repair Added",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnUpdateRepair_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetSelectedRepairId(out int repairId))
                return;

            if (!ValidateRepairForm(out int customerId, out DeviceType type, out string problem,
                                    out DateTime date, out Status status, out decimal cost))
                return;

            Backend.UPDATE_REPAIR_REQUEST_DETAILS(repairId, customerId, type, problem, date, status, cost);

            LoadAllData();
            SelectRepairInGrid(repairId);
            MessageBox.Show($"Repair #{repairId} was updated.", "Repair Updated",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnDeleteRepair_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetSelectedRepairId(out int repairId))
                return;

            var answer = MessageBox.Show($"Delete repair request #{repairId}?", "Confirm Delete",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes)
                return;

            Backend.DELETE_REPAIR_REQUEST_WHERE_REPAIR_ID(repairId);

            LoadAllData();
            ClearRepairForm();
        }

        private void BtnClearRepair_Click(object sender, RoutedEventArgs e)
        {
            ClearRepairForm();
        }

        private void DgRepairs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DgRepairs.SelectedItem is not RepairRow row)
                return;

            TxtRepairId.Text = row.RepairID.ToString();
            CmbRepairCustomer.SelectedValue = row.CustomerID;   // also fills ID/phone/email
            SelectComboItemByText(CmbDeviceType, row.DeviceType);
            TxtProblemDescription.Text = row.ProblemDescription;
            DpRepairDate.SelectedDate = row.RepairDate;
            SelectComboItemByText(CmbRepairStatus, row.Status);
            TxtServiceCost.Text = row.ServiceCost.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private void ClearRepairForm()
        {
            DgRepairs.SelectedItem = null;
            TxtRepairId.Text = "(auto)";
            CmbRepairCustomer.SelectedIndex = -1;
            CmbDeviceType.SelectedIndex = -1;
            TxtProblemDescription.Clear();
            DpRepairDate.SelectedDate = DateTime.Today;
            CmbRepairStatus.SelectedIndex = 0;   // Pending
            TxtServiceCost.Clear();
        }

        private bool TryGetSelectedRepairId(out int id)
        {
            if (int.TryParse(TxtRepairId.Text, out id))
                return true;

            MessageBox.Show("Select a repair request from the list first.", "No Repair Selected",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        private bool ValidateRepairForm(out int customerId, out DeviceType type, out string problem,
                                        out DateTime date, out Status status, out decimal cost)
        {
            customerId = 0;
            type = default;
            status = default;
            date = default;
            cost = 0m;
            problem = TxtProblemDescription.Text.Trim();

            if (CmbRepairCustomer.SelectedItem is not CustomerRow customer)
                return Invalid("Choose a customer.", CmbRepairCustomer);
            customerId = customer.CustomerID;

            string deviceText = GetComboText(CmbDeviceType);
            if (deviceText.Length == 0)
                return Invalid("Choose a device type.", CmbDeviceType);
            if (!TryParseDeviceType(deviceText, out type))
                return Invalid($"\"{deviceText}\" isn't supported yet. The DeviceType enum only has: " +
                               string.Join(", ", Enum.GetNames<DeviceType>()) + ".", CmbDeviceType);

            if (problem.Length == 0)
                return Invalid("Describe the problem.", TxtProblemDescription);

            if (DpRepairDate.SelectedDate is not DateTime picked)
                return Invalid("Pick a repair date.", DpRepairDate);
            date = picked.Date;

            string statusText = GetComboText(CmbRepairStatus);
            if (!TryParseStatus(statusText, out status))
                return Invalid("Choose a status.", CmbRepairStatus);

            string costText = TxtServiceCost.Text.Trim().TrimStart('$');
            if (!decimal.TryParse(costText, NumberStyles.Number, CultureInfo.CurrentCulture, out cost) &&
                !decimal.TryParse(costText, NumberStyles.Number, CultureInfo.InvariantCulture, out cost))
                return Invalid("Service cost must be a number (e.g. 150.00).", TxtServiceCost);
            if (cost < 0)
                return Invalid("Service cost can't be negative.", TxtServiceCost);

            return true;
        }

        private void SelectRepairInGrid(int id)
        {
            var row = _repairRows.FirstOrDefault(r => r.RepairID == id);
            if (row != null)
            {
                DgRepairs.SelectedItem = row;
                DgRepairs.ScrollIntoView(row);
            }
        }

        // =====================================================================
        // Invoice
        // =====================================================================

        private void BtnGenerateInvoice_Click(object sender, RoutedEventArgs e)
        {
            GenerateInvoiceForSelectedRepair();
        }

        private void GenerateInvoiceForSelectedRepair()
        {
            if (DgRepairs.SelectedItem is not RepairRow row)
            {
                MessageBox.Show("Select a repair request in the list first.", "Generate Invoice",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Customer customer = _customers.FirstOrDefault(c => c.CustomerId == row.CustomerID)
                                ?? Backend.SELECT_FROM_CUSTOMER_WHERE_CUSTOMER_ID(row.CustomerID).customer;

            // use the cleaned-up text so the invoice says "In Progress" / "Laptop", not raw DB values
            var invoiceRequest = new RepairRequest
            {
                RepairID = row.RepairID,
                CustomerID = row.CustomerID,
                DeviceType = row.DeviceType,
                ProblemDescription = row.ProblemDescription,
                RepairDate = row.RepairDate,
                Status = row.Status,
                ServiceCost = row.ServiceCost
            };

            try
            {
                Summary.write(invoiceRequest, customer);
                string fullPath = System.IO.Path.GetFullPath(Summary.Last_Summary_File_Path ?? "");
                MessageBox.Show($"Invoice saved to:\n{fullPath}", "Invoice Generated",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not save the invoice:\n{ex.Message}", "Invoice Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private static bool Invalid(string message, Control focusTarget)
        {
            MessageBox.Show(message, "Check the form", MessageBoxButton.OK, MessageBoxImage.Warning);
            focusTarget.Focus();
            return false;
        }

        private static string GetComboText(ComboBox combo)
        {
            return combo.SelectedItem is ComboBoxItem item ? item.Content?.ToString() ?? "" : "";
        }

        private static void SelectComboItemByText(ComboBox combo, string text)
        {
            combo.SelectedItem = combo.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(i => string.Equals(i.Content?.ToString(), text, StringComparison.OrdinalIgnoreCase));
        }

        private static bool TryParseDeviceType(string text, out DeviceType type)
        {
            return Enum.TryParse(text.Replace(" ", "_"), ignoreCase: true, out type);
        }

        private static bool TryParseStatus(string text, out Status status)
        {
            return Enum.TryParse(text.Replace(" ", "_"), ignoreCase: true, out status);
        }

        /// <summary>
        /// Turns whatever is stored in the DB ("COMPLETED", "In Progress", "2", ...) into the
        /// text the XAML expects ("Pending", "In Progress", "Completed") so the status badge colours work.
        /// </summary>
        private static string NormalizeStatus(string? raw)
        {
            string value = (raw ?? "").Trim();

            if (int.TryParse(value, out int n) && Enum.IsDefined(typeof(Status), n))
                value = ((Status)n).ToString();

            return value.Replace("_", " ").ToLowerInvariant() switch
            {
                "pending" => "Pending",
                "in progress" => "In Progress",
                "completed" => "Completed",
                _ => value
            };
        }

        /// <summary>Turns "LAPTOP" / "1" / "laptop" into "Laptop" to match the ComboBox items.</summary>
        private static string NormalizeDeviceType(string? raw)
        {
            string value = (raw ?? "").Trim();

            if (int.TryParse(value, out int n) && Enum.IsDefined(typeof(DeviceType), n))
                value = ((DeviceType)n).ToString();

            if (value.Length == 0)
                return value;

            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.Replace("_", " ").ToLowerInvariant());
        }
    }
}

