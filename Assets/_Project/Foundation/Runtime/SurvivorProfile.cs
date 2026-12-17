using UnityEngine;
namespace WorldFoundation
{
    [CreateAssetMenu(menuName="World Foundation/Survivor Profile")]
    public sealed class SurvivorProfile:ScriptableObject
    {
        public SurvivorTraits Traits=new SurvivorTraits();
        public Color Colour=Color.green;
        [Tooltip("Equipped clothing outfit providing thermal insulation and waterproofing. Decoupled from biological persona.")]
        public ClothingProfile EquippedClothing;
        void OnValidate()
        {
            if(string.IsNullOrWhiteSpace(Traits.Id))Traits.Id=System.Guid.NewGuid().ToString("N");
            SyncClothing();
        }
        public void SyncClothing()
        {
            if((object)EquippedClothing!=null)
            {
                Traits.Insulation=EquippedClothing.Insulation;
                Traits.Waterproofing=EquippedClothing.Waterproofing;
            }
        }
    }
}
