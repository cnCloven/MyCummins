$a=[Reflection.Assembly]::LoadFrom('D:\odx\Intelect\INSITE\Cummins.INSITE.Kernel.MetadataServices.dll')
$t=$a.GetType('Cummins.INSITE.Kernel.MetadataServices.MetadataProviders.XmlResource')
$x=$t.GetConstructor([Type[]]@([string])).Invoke([object[]]@('D:\odx\Intelect\INSITE\FaultsInfo_ZH.xml'))
$g=$t.GetMethod('GetResourceString',[Reflection.BindingFlags]'Public,NonPublic,Instance')
foreach($id in '11305','3884','4023','4846','12849'){
  Write-Output ("$id => " + ($g.Invoke($x,[object[]]@($id)) -join '|'))
}
