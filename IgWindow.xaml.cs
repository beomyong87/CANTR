using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CANTR
{
    public class IgMessageItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private bool _isEnabled;
        public bool IsEnabled { get => _isEnabled; set { _isEnabled = value; CurrentTime = CycleMs; OnPropertyChanged("IsEnabled"); } }
        public int Channel { get; set; } = 1;
        public string IdHex { get; set; } = "100";
        public int Dlc { get; set; } = 8;
        private string _dataHex = "00 00 00 00 00 00 00 00";
        public string DataHex { get => _dataHex; set { _dataHex = value; OnPropertyChanged("DataHex"); } }
        public int CycleMs { get; set; } = 100;
        public int CurrentTime { get; set; } = 0;
    }

    public partial class IgWindow : Window
    {
        private VectorHardware[] _hwList;
        private CanChannelConfig[] _configs;
        private ConcurrentQueue<CanMessage> _txQueue;
        private ObservableCollection<IgMessageItem> _igList = new ObservableCollection<IgMessageItem>();
        private CancellationTokenSource _masterCts;

        public IgWindow(VectorHardware[] hwList, CanChannelConfig[] configs, ConcurrentQueue<CanMessage> txQueue)
        {
            InitializeComponent();
            _hwList = hwList;
            _configs = configs;
            _txQueue = txQueue;
            IgDataGrid.ItemsSource = _igList;
            _igList.Add(new IgMessageItem());
            StartMasterTransmitLoop();
        }

        private void BtnAddRow_Click(object sender, RoutedEventArgs e) => _igList.Add(new IgMessageItem());
        private void BtnRemoveRow_Click(object sender, RoutedEventArgs e) { if (IgDataGrid.SelectedItem is IgMessageItem item) _igList.Remove(item); }

        private void DataHex_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = new Regex("[^a-fA-F0-9]+").IsMatch(e.Text);
        }

        private void DataHex_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox tb)
            {
                // 입력 중인 위치 저장
                int oldStart = tb.SelectionStart;
                string raw = tb.Text