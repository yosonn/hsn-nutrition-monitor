'use strict';
// Flour and batter labels can contain a whole noodle name. A plate of corn
// bread, for example, cannot by itself justify a rice-vermicelli portion.
const riceVermicelli=/(?<!糯|玉|粘|黏|蓬萊|在來)米粉(?!糕|漿|糊|團|糰|餅|麵包)/;
const riceNoodle=new RegExp(riceVermicelli.source+'|米線');
const strands=/麵(?!粉|皮|筋|包|糊|衣|團|糰|茶|餅|龜)/;
const noodleWord=new RegExp(strands.source+'|冬粉|'+riceNoodle.source);
module.exports={riceVermicelli,riceNoodle,noodleWord};
