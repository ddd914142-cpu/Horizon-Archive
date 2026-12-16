param([int]$TargetPid, [string]$Expected)
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$root = [System.Windows.Automation.AutomationElement]::RootElement
$condition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $TargetPid)
foreach ($window in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $condition)) {
    foreach ($item in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
        if ($item.Current.Name.Contains($Expected)) {
            $ancestor = $item
            while ($null -ne $ancestor) {
                if ($ancestor.Current.ControlType -eq [System.Windows.Automation.ControlType]::Window -and $ancestor.Current.NativeWindowHandle -ne 0) {
                    Write-Output $ancestor.Current.NativeWindowHandle
                    exit 0
                }
                $ancestor = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($ancestor)
            }
            Write-Output $window.Current.NativeWindowHandle
            exit 0
        }
    }
}
throw 'Expected native message not found'
