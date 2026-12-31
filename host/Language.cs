partial class Bread {
 Task modelReady;
 // No search terms, descriptions or instance details leave the device.
 static async Task LoadModel(){
    // The registry hashes describe decompressed data. HTTP ranges refer to the compressed representation.
    using var client=new HttpClient(new HttpClientHandler{AutomaticDecompression=System.Net.DecompressionMethods.GZip}){
       Timeout=TimeSpan.FromMinutes(3)};
    var manifest=JsonNode.Parse(File.ReadAllBytes(Path.Combine(Bin,"web","ru-model.json")))["enru"].AsObject();
    await Task.WhenAll(manifest.Select(async part=>{
       var item=part.Value;
       var filename=Key(new Uri(item.S("name")).AbsolutePath.TrimStart('/'));
       var output=Safe(FileAt("language"),filename);
       await Transfers.Fetch(client,"https://bergamot.s3.amazonaws.com/models/enru/"+filename,
          output,item.S("expectedSha256Hash"),(long)item["size"],(_,_,_)=>{},default,resumable:false);
    }));
 }
}
