param([int]$TargetPid, [string]$ButtonText)
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$root = [System.Windows.Automation.AutomationElement]::RootElement
$condition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $TargetPid)
$windows = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $condition)
$name = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $ButtonText)
$button = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
$both = New-Object System.Windows.Automation.AndCondition($name, $button)
foreach ($window in $windows) {
    $item = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $both)
    if ($null -ne $item -and $item.Current.IsEnabled) {
        $pattern = $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $pattern.Invoke(); Write-Output 'INVOKED'; exit 0
    }
}
throw 'Test application button not found'
