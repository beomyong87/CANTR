using System.Windows;

namespace CANTR
{
    // 3개 채널의 설정을 담기 위한 데이터 구조체
    public class CanChannelConfig
    {
        public bool IsEnabled { get; set; }
        public int HwIndex { get; set; }
        public uint Baudrate { get; set; }
    }

    public partial class HardwareSetupWindow : Window
    {
        // 메인 창으로 넘겨줄 3채널 설정 배열
        public CanChannelConfig[] ChannelConfigs { get; private set; }

        public HardwareSetupWindow(CanChannelConfig[] currentConfigs)
        {
            InitializeComponent();

            // UI 초기화 로직
            if (currentConfigs != null && currentConfigs.Length == 3)
            {
                // CH1 세팅
                ChkCh1.IsChecked = currentConfigs[0].IsEnabled;
                CmbHw1.SelectedIndex = currentConfigs[0].HwIndex;
                SetBaudrateCombo(CmbBaud1, currentConfigs[0].Baudrate);

                // CH2 세팅
                ChkCh2.IsChecked = currentConfigs[1].IsEnabled;
                CmbHw2.SelectedIndex = currentConfigs[1].HwIndex;
                SetBaudrateCombo(CmbBaud2, currentConfigs[1].Baudrate);

                // CH3 세팅
                ChkCh3.IsChecked = currentConfigs[2].IsEnabled;
                CmbHw3.SelectedIndex = currentConfigs[2].HwIndex;
                SetBaudrateCombo(CmbBaud3, currentConfigs[2].Baudrate);
            }
        }

        private void SetBaudrateCombo(System.Windows.Controls.ComboBox cmb, uint baudrate)
        {
            if (baudrate == 125000) cmb.SelectedIndex = 0;
            else if (baudrate == 250000) cmb.SelectedIndex = 1;
            else if (baudrate == 500000) cmb.SelectedIndex = 2;
            else if (baudrate == 1000000) cmb.SelectedIndex = 3;
            else cmb.SelectedIndex = 2; // 기본 500k
        }

        private uint GetBaudrateFromCombo(System.Windows.Controls.ComboBox cmb)
        {
            string baudText = cmb.Text.Split(' ')[0];
            uint.TryParse(baudText, out uint baudrate);
            return baudrate;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            // 사용자가 선택한 UI 값을 배열에 담아서 저장
            ChannelConfigs = new CanChannelConfig[3];

            ChannelConfigs[0] = new CanChannelConfig { IsEnabled = ChkCh1.IsChecked == true, HwIndex = CmbHw1.SelectedIndex, Baudrate = GetBaudrateFromCombo(CmbBaud1) };
            ChannelConfigs[1] = new CanChannelConfig { IsEnabled = ChkCh2.IsChecked == true, HwIndex = CmbHw2.SelectedIndex, Baudrate = GetBaudrateFromCombo(CmbBaud2) };
            ChannelConfigs[2] = new CanChannelConfig { IsEnabled = ChkCh3.IsChecked == true, HwIndex = CmbHw3.SelectedIndex, Baudrate = GetBaudrateFromCombo(CmbBaud3) };

            this.DialogResult = true;
            this.Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}